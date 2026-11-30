use aura_win32::backup::BackupState;
use aura_win32::coordinator::TransactionState;
use aura_win32::theme::{self, AppTheme};
use serde::Serialize;
use tauri::{AppHandle, Emitter, Manager};

use super::{catalog, preset, widget_layout::WidgetLayout};
use crate::state::AppState;

const EVENT: &str = "auradesk://automation-changed";

#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) enum Target {
    Profile(String),
    Collection(String),
    Mode,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) struct AppRule {
    pub id: String,
    pub name: String,
    pub target: Target,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) struct ScheduleRule {
    pub mode: AppTheme,
    pub target: Target,
}

#[derive(Clone, Serialize, Default)]
pub(crate) struct AutomationStatus {
    source: &'static str,
    label: Option<String>,
    schedule_waiting: bool,
    error: Option<String>,
}

#[derive(Clone)]
struct Snapshot {
    windows: BackupState,
    widgets: WidgetLayout,
}

impl Snapshot {
    async fn capture(app: &AppHandle, state: &AppState) -> Result<Self, String> {
        let windows = state.backup.lock().await.capture_initial_state().map_err(|e| e.to_string())?;
        let app = app.clone();
        let widgets = tokio::task::spawn_blocking(move || WidgetLayout::capture(&app))
            .await.map_err(|e| e.to_string())??;
        Ok(Self { windows, widgets })
    }

    fn equivalent(&self, other: &Self) -> bool {
        same(&self.windows.system, &other.windows.system) && same(&self.widgets, &other.widgets)
    }

    async fn restore(self, app: &AppHandle, state: &AppState) -> Result<(), String> {
        let report = {
            let backup = state.backup.lock().await;
            let current = backup.capture_initial_state().map_err(|e| e.to_string())?;
            if same(&current.system, &self.windows.system) {
                None
            } else {
                Some(backup.restore_from_state(&self.windows).map_err(|e| e.to_string())?)
            }
        };
        let current = WidgetLayout::capture(app)?;
        if !same(&current, &self.widgets) {
            self.widgets.apply(app).await?;
        }
        if let Some(report) = report.filter(|report| !report.success) {
            return Err(report.failed_items.join("; "));
        }
        Ok(())
    }
}

fn same(value: &impl Serialize, other: &impl Serialize) -> bool {
    match (serde_json::to_value(value), serde_json::to_value(other)) {
        (Ok(a), Ok(b)) => a == b,
        _ => false,
    }
}

struct Ownership {
    baseline: Snapshot,
    applied: Snapshot,
    generation: u64,
}

#[derive(Default)]
pub(crate) struct Automation {
    current_app: Option<AppRule>,
    owner: Option<Ownership>,
    pending: Option<ScheduleRule>,
    manual_hold: bool,
    status: AutomationStatus,
}

enum Trigger {
    App(Option<AppRule>),
    Schedule(ScheduleRule),
    CancelSchedule,
}

pub(crate) async fn app_changed(app: &AppHandle, rule: Option<AppRule>) -> bool {
    dispatch(app, Trigger::App(rule)).await
}

pub(crate) async fn schedule_changed(app: &AppHandle, rule: ScheduleRule) -> bool {
    dispatch(app, Trigger::Schedule(rule)).await
}

pub(crate) async fn cancel_schedule(app: &AppHandle) {
    dispatch(app, Trigger::CancelSchedule).await;
}

async fn dispatch(app: &AppHandle, trigger: Trigger) -> bool {
    let state = app.state::<AppState>();
    let generation = state.coordinator.manual_generation();
    let mut engine = state.automation.lock().await;
    if matches!(trigger, Trigger::CancelSchedule) {
        engine.pending = None;
        engine.publish(app);
        return true;
    }
    if matches!(&trigger, Trigger::App(rule) if *rule == engine.current_app) {
        return true;
    }
    let guard = loop {
        if let Ok(guard) = state.coordinator.acquire_automatic(TransactionState::Applying) {
            break guard;
        }
        tokio::time::sleep(std::time::Duration::from_millis(100)).await;
    };
    let result = engine.handle(app, &state, trigger, generation).await;
    if let Err(error) = result {
        tracing::warn!("Desktop automation: {error}");
        engine.status = AutomationStatus { source: "error", error: Some(error), ..Default::default() };
    }
    drop(guard);
    engine.publish(app);
    true
}

impl Automation {
    fn publish(&mut self, app: &AppHandle) {
        self.status.schedule_waiting = self.pending.is_some();
        let _ = app.emit(EVENT, &self.status);
    }

    async fn handle(&mut self, app: &AppHandle, state: &AppState, trigger: Trigger, generation: u64) -> Result<(), String> {
        let latest = state.coordinator.manual_generation();
        let current = Snapshot::capture(app, state).await?;
        let interrupted = self.owner.as_ref().is_some_and(|owner| {
            owner.generation != latest || !owner.applied.equivalent(&current)
        });
        if interrupted || latest != generation {
            self.owner = None;
            self.pending = None;
            self.manual_hold = self.current_app.is_some();
            self.status = AutomationStatus { source: "manual", ..Default::default() };
            if let Trigger::App(rule) = trigger {
                self.current_app = rule;
                self.manual_hold = self.current_app.is_some();
            }
            return Ok(());
        }

        match trigger {
            Trigger::Schedule(rule) if self.owner.is_some() => self.pending = Some(rule),
            Trigger::Schedule(rule) if !self.manual_hold => self.apply_schedule(app, state, rule, current).await?,
            Trigger::App(rule) => {
                self.current_app = rule.clone();
                self.manual_hold = false;
                if let Some(rule) = rule {
                    let previous_owner = self.owner.take();
                    if let Some(owner) = &previous_owner {
                        if matches!(rule.target, Target::Collection(_)) {
                            owner.baseline.clone().restore(app, state).await?;
                        }
                    }
                    match apply_target(app, state, &rule.target).await {
                        Ok(label) => match Snapshot::capture(app, state).await {
                            Ok(applied) => {
                                let baseline = previous_owner.map_or(current, |owner| owner.baseline);
                                self.owner = Some(Ownership { baseline, applied, generation: latest });
                                self.status = AutomationStatus { source: "app", label: Some(format!("{} · {label}", rule.name)), ..Default::default() };
                            }
                            Err(error) => {
                                current.restore(app, state).await?;
                                self.owner = previous_owner;
                                return Err(error);
                            }
                        },
                        Err(error) => {
                            current.restore(app, state).await?;
                            self.owner = previous_owner;
                            // An unavailable rule cannot keep a previous application's profile active.
                            if let Some(owner) = self.owner.take() {
                                owner.baseline.restore(app, state).await?;
                            }
                            if let Some(schedule) = self.pending.take() {
                                let baseline = Snapshot::capture(app, state).await?;
                                return self.apply_schedule(app, state, schedule, baseline).await;
                            }
                            return Err(error);
                        }
                    }
                } else if let Some(owner) = self.owner.take() {
                    owner.baseline.restore(app, state).await?;
                    if let Some(schedule) = self.pending.take() {
                        let baseline = Snapshot::capture(app, state).await?;
                        self.apply_schedule(app, state, schedule, baseline).await?;
                    } else {
                        self.status = AutomationStatus { source: "restored", ..Default::default() };
                    }
                }
            }
            Trigger::Schedule(_) | Trigger::CancelSchedule => {}
        }
        Ok(())
    }

    async fn apply_schedule(&mut self, app: &AppHandle, state: &AppState, rule: ScheduleRule, before: Snapshot) -> Result<(), String> {
        let label = if rule.target == Target::Mode {
            None
        } else {
            match apply_target(app, state, &rule.target).await {
                Ok(label) => Some(label),
                Err(error) => {
                    before.restore(app, state).await?;
                    set_mode(rule.mode).await?;
                    self.status = AutomationStatus { source: "schedule_fallback", error: Some(error), ..Default::default() };
                    return Ok(());
                }
            }
        };
        if label.is_none() {
            if let Err(error) = set_mode(rule.mode).await {
                before.restore(app, state).await?;
                return Err(error);
            }
        }
        self.status = AutomationStatus { source: "schedule", label, ..Default::default() };
        Ok(())
    }
}

async fn apply_target(app: &AppHandle, state: &AppState, target: &Target) -> Result<String, String> {
    match target {
        Target::Profile(id) => preset::automatic_profile(app, state, id).await,
        Target::Collection(id) => catalog::automatic_collection(app, state, id).await,
        Target::Mode => Err("Missing automation target".into()),
    }
}

async fn set_mode(mode: AppTheme) -> Result<(), String> {
    tokio::task::spawn_blocking(move || theme::set_app_theme(mode)).await
        .map_err(|e| e.to_string())?.map_err(|e| e.to_string())
}

#[tauri::command]
pub(crate) async fn automation_status(state: tauri::State<'_, AppState>) -> Result<AutomationStatus, String> {
    let engine = state.automation.lock().await;
    if engine.owner.as_ref().is_some_and(|owner| owner.generation != state.coordinator.manual_generation()) {
        return Ok(AutomationStatus { source: "manual", ..Default::default() });
    }
    Ok(engine.status.clone())
}
