use std::collections::BTreeSet;
use std::fs;
use std::io::{self, BufRead, BufReader, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, Stdio};
use std::sync::{mpsc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

use aura_win32::{backup::write_file_atomic, coordinator::TransactionState};
use serde::{Deserialize, Serialize};
use tauri::{AppHandle, Emitter, Manager, WebviewWindow};
use crate::state::AppStateHandle;

use super::{mutation, settings};

const WIDGETS: [&str; 6] = [
    "clock",
    "standbyclockxl",
    "standbycalendar",
    "worldclocktrio",
    "systemmonitor",
    "notes",
];
const STARTUP_TIMEOUT: Duration = Duration::from_secs(45);
const RESPONSE_TIMEOUT: Duration = Duration::from_secs(15);

#[derive(Default)]
pub struct OmniWidgets(Mutex<Option<Host>>);

struct Host {
    process: Child,
    responses: mpsc::Receiver<String>,
    active: BTreeSet<String>,
}

#[derive(Clone, Serialize)]
pub struct WidgetStatus {
    available: bool,
    active: BTreeSet<String>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub(crate) struct OmniLayout {
    pub active: BTreeSet<String>,
    positions: Vec<WidgetPosition>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct WidgetPosition {
    widget_id: String,
    left_dip: f64,
    top_dip: f64,
    width_dip: f64,
    height_dip: f64,
    monitor_device_name: String,
    is_ghost_mode: bool,
    is_visible: bool,
}

pub(crate) fn snapshot(app: &AppHandle) -> Result<OmniLayout, String> {
    let dir = settings::data_dir().ok_or("AuraDesk data directory unavailable")?;
    let state = app.state::<OmniWidgets>();
    let mut host = state.0.lock().unwrap_or_else(|e| e.into_inner());
    discard_if_exited(&mut host);
    let active = host.as_ref().map(|h| h.active.clone()).unwrap_or_else(|| {
        WIDGETS.iter().filter(|id| marker(&dir, id).is_file()).map(|id| (*id).to_owned()).collect()
    });
    let positions = match fs::read(dir.join("omni_clock_layout.json")) {
        Ok(json) => serde_json::from_slice::<Vec<WidgetPosition>>(&json).map_err(|e| e.to_string())?
            .into_iter().filter(|position| widget_key(&position.widget_id).is_some()).collect(),
        Err(error) if error.kind() == io::ErrorKind::NotFound => Vec::new(),
        Err(error) => return Err(error.to_string()),
    };
    Ok(OmniLayout { active, positions })
}

fn widget_key(id: &str) -> Option<&str> {
    id.strip_prefix("omniwidget.base.").filter(|key| WIDGETS.contains(key))
}

fn fit_positions(app: &AppHandle, positions: &mut [WidgetPosition]) -> Result<(), String> {
    if positions.is_empty() {
        return Ok(());
    }
    let monitors = app.available_monitors().map_err(|e| e.to_string())?;
    let primary = app.primary_monitor().map_err(|e| e.to_string())?;
    let mut fallback_index = 0.0;
    for position in positions {
        let matching = monitors.iter().find(|m| m.name() == Some(&position.monitor_device_name));
        let monitor = matching.or(primary.as_ref()).or(monitors.first()).ok_or("No display is available")?;
        let factor = monitor.scale_factor();
        let work = monitor.work_area();
        let left = f64::from(work.position.x) / factor;
        let top = f64::from(work.position.y) / factor;
        let max_x = left + (f64::from(work.size.width) / factor - position.width_dip).max(0.0);
        let max_y = top + (f64::from(work.size.height) / factor - position.height_dip).max(0.0);
        if matching.is_none() {
            let offset = 24.0 + fallback_index * 36.0;
            position.left_dip = left + offset;
            position.top_dip = top + offset;
            fallback_index += 1.0;
        }
        position.left_dip = position.left_dip.clamp(left, max_x);
        position.top_dip = position.top_dip.clamp(top, max_y);
        if let Some(name) = monitor.name() {
            position.monitor_device_name = name.clone();
        }
    }
    Ok(())
}

pub(crate) fn apply_layout(app: &AppHandle, mut layout: OmniLayout) -> Result<(), String> {
    if layout.active.iter().any(|id| !WIDGETS.contains(&id.as_str()))
        || layout.positions.iter().any(|pos| widget_key(&pos.widget_id).is_none()
            || ![pos.left_dip, pos.top_dip, pos.width_dip, pos.height_dip].into_iter().all(f64::is_finite)
            || pos.width_dip <= 0.0 || pos.height_dip <= 0.0)
    {
        return Err("Invalid OmniWidget layout".into());
    }
    let dir = settings::data_dir().ok_or("AuraDesk data directory unavailable")?;
    let exe = executable(app);
    if !layout.active.is_empty() && exe.is_none() {
        return Err("OmniWidget is unavailable".into());
    }
    fit_positions(app, &mut layout.positions)?;
    for position in &mut layout.positions {
        position.is_visible = widget_key(&position.widget_id).is_some_and(|id| layout.active.contains(id));
    }
    let state = app.state::<OmniWidgets>();
    let mut host = state.0.lock().unwrap_or_else(|e| e.into_inner());
    host.take();
    let path = dir.join("omni_clock_layout.json");
    let json = serde_json::to_vec(&layout.positions).map_err(|e| e.to_string())?;
    write_file_atomic(&path, &json).map_err(|e| e.to_string())?;
    for id in WIDGETS {
        let path = marker(&dir, id);
        if layout.active.contains(id) {
            fs::write(path, []).map_err(|e| e.to_string())?;
        } else if let Err(error) = fs::remove_file(path) {
            if error.kind() != io::ErrorKind::NotFound {
                return Err(error.to_string());
            }
        }
    }
    if let Some(exe) = exe.as_ref() {
        *host = restore_host(exe, &dir)?;
    }
    let _ = app.emit("auradesk://omni-widgets-updated", WidgetStatus {
        available: exe.is_some(),
        active: layout.active,
    });
    Ok(())
}

fn executable(app: &AppHandle) -> Option<PathBuf> {
    let relative = Path::new("omniwidget").join("OmniWidget.App.exe");
    #[cfg(debug_assertions)]
    {
        let local = Path::new(env!("CARGO_MANIFEST_DIR")).join(&relative);
        if local.is_file() {
            return Some(local);
        }
    }
    let path = app.path().resource_dir().ok()?.join(relative);
    path.is_file().then_some(path)
}

fn marker(dir: &Path, widget: &str) -> PathBuf {
    dir.join(format!("omni_{widget}_enabled"))
}

impl Host {
    fn start(exe: &Path, dir: &Path) -> Result<Self, String> {
        fs::create_dir_all(dir).map_err(|e| e.to_string())?;
        let mut process = Command::new(exe)
            .arg("--auradesk-widgets")
            .arg(dir.join("omni_clock_layout.json"))
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::null())
            .spawn()
            .map_err(|e| e.to_string())?;
        let output = process.stdout.take().expect("piped stdout");
        let (sender, responses) = mpsc::channel();
        thread::spawn(move || {
            for line in BufReader::new(output).lines().map_while(Result::ok) {
                if sender.send(line).is_err() {
                    break;
                }
            }
        });
        let host = Self {
            process,
            responses,
            active: BTreeSet::new(),
        };
        match host.responses.recv_timeout(STARTUP_TIMEOUT) {
            Ok(message) if message == "ready" => Ok(host),
            Err(mpsc::RecvTimeoutError::Timeout) => Err(format!(
                "OmniWidget did not start within {} seconds",
                STARTUP_TIMEOUT.as_secs()
            )),
            _ => Err("OmniWidget failed to initialize".into()),
        }
    }

    fn set(&mut self, widget: &str, enabled: bool) -> Result<(), String> {
        if self.active.contains(widget) == enabled {
            return Ok(());
        }
        let action = if enabled { '+' } else { '-' };
        let input = self
            .process
            .stdin
            .as_mut()
            .ok_or("OmniWidget connection closed")?;
        writeln!(input, "{action}omniwidget.base.{widget}").map_err(|e| e.to_string())?;
        if self.responses.recv_timeout(RESPONSE_TIMEOUT).as_deref() != Ok("ok") {
            return Err(format!("OmniWidget could not update {widget}"));
        }
        if enabled {
            self.active.insert(widget.into());
        } else {
            self.active.remove(widget);
        }
        Ok(())
    }
}

impl Drop for Host {
    fn drop(&mut self) {
        drop(self.process.stdin.take());
        let deadline = Instant::now() + Duration::from_secs(2);
        while Instant::now() < deadline {
            match self.process.try_wait() {
                Ok(Some(_)) => return,
                Ok(None) => thread::sleep(Duration::from_millis(20)),
                Err(_) => break,
            }
        }
        let _ = self.process.kill();
        let _ = self.process.wait();
    }
}

impl OmniWidgets {
    pub fn stop(&self) {
        self.0.lock().unwrap_or_else(|e| e.into_inner()).take();
    }
}

fn discard_if_exited(host: &mut Option<Host>) {
    if host
        .as_mut()
        .is_some_and(|h| !matches!(h.process.try_wait(), Ok(None)))
    {
        host.take();
    }
}

fn restore_host(exe: &Path, dir: &Path) -> Result<Option<Host>, String> {
    let mut enabled = WIDGETS
        .into_iter()
        .filter(|widget| marker(dir, widget).is_file())
        .peekable();
    if enabled.peek().is_none() {
        return Ok(None);
    }
    let mut host = Host::start(exe, dir)?;
    for widget in enabled {
        host.set(widget, true)?;
    }
    Ok(Some(host))
}

pub fn restore(app: AppHandle) {
    tauri::async_runtime::spawn_blocking(move || {
        let state = app.state::<OmniWidgets>();
        let mut host = state.0.lock().unwrap_or_else(|e| e.into_inner());
        if host.is_none() {
            if let (Some(dir), Some(exe)) = (settings::data_dir(), executable(&app)) {
                match restore_host(&exe, &dir) {
                    Ok(value) => *host = value,
                    Err(error) => tracing::warn!("OmniWidget restore: {error}"),
                }
            }
        }
    });
}

#[tauri::command]
pub async fn omni_widgets_status(
    window: WebviewWindow,
    app: AppHandle,
) -> Result<WidgetStatus, String> {
    mutation::require_main_window(&window)?;
    tauri::async_runtime::spawn_blocking(move || {
        let state = app.state::<OmniWidgets>();
        let mut host = state.0.lock().unwrap_or_else(|e| e.into_inner());
        discard_if_exited(&mut host);
        WidgetStatus {
            available: executable(&app).is_some(),
            active: host.as_ref().map(|h| h.active.clone()).unwrap_or_default(),
        }
    })
    .await
    .map_err(|e| e.to_string())
}

#[tauri::command]
pub async fn omni_widgets_set(
    window: WebviewWindow,
    app: AppHandle,
    widget: String,
    enabled: bool,
    app_state: AppStateHandle<'_>,
) -> Result<WidgetStatus, String> {
    mutation::require_main_window(&window)?;
    let _guard = app_state.coordinator.acquire(TransactionState::Applying).map_err(|e| e.to_string())?;
    if !WIDGETS.contains(&widget.as_str()) {
        return Err("Unknown OmniWidget".into());
    }
    tauri::async_runtime::spawn_blocking(move || {
        let dir = settings::data_dir().ok_or("AuraDesk data directory unavailable")?;
        let exe = executable(&app).ok_or("OmniWidget is unavailable")?;
        let state = app.state::<OmniWidgets>();
        let mut host = state.0.lock().unwrap_or_else(|e| e.into_inner());
        discard_if_exited(&mut host);
        if host.is_none() && enabled {
            *host = match restore_host(&exe, &dir)? {
                Some(restored) => Some(restored),
                None => Some(Host::start(&exe, &dir)?),
            };
        }
        if let Some(running) = host.as_mut() {
            if let Err(error) = running.set(&widget, enabled) {
                host.take();
                return Err(error);
            }
        }
        let path = marker(&dir, &widget);
        let persisted = if enabled {
            fs::write(path, [])
        } else {
            fs::remove_file(path).or_else(|e| {
                if e.kind() == io::ErrorKind::NotFound {
                    Ok(())
                } else {
                    Err(e)
                }
            })
        };
        if let Err(error) = persisted {
            if let Some(running) = host.as_mut() {
                if running.set(&widget, !enabled).is_err() {
                    host.take();
                }
            }
            return Err(error.to_string());
        }
        if host.as_ref().is_some_and(|h| h.active.is_empty()) {
            host.take();
        }
        Ok(WidgetStatus {
            available: true,
            active: host.as_ref().map(|h| h.active.clone()).unwrap_or_default(),
        })
    })
    .await
    .map_err(|e| e.to_string())?
}
