use std::fmt::Write as FmtWrite;
use std::fs::{self, OpenOptions};
use std::io::Write;
use std::path::PathBuf;
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::Mutex;
use std::time::{SystemTime, UNIX_EPOCH};
use tracing::field::{Field, Visit};
use tracing::span::{Attributes, Id, Record};
use tracing::{Event, Level, Metadata, Subscriber};

const MAX_LOG_FILE_BYTES: u64 = 2 * 1024 * 1024; // 2 MB xoay vòng đơn giản

struct MessageVisitor {
    message: String,
    fields: String,
}

impl MessageVisitor {
    fn new() -> Self {
        Self {
            message: String::new(),
            fields: String::new(),
        }
    }
}

impl Visit for MessageVisitor {
    fn record_debug(&mut self, field: &Field, value: &dyn std::fmt::Debug) {
        if field.name() == "message" {
            let _ = write!(&mut self.message, "{:?}", value);
        } else {
            if !self.fields.is_empty() {
                self.fields.push(' ');
            }
            let _ = write!(&mut self.fields, "{}={:?}", field.name(), value);
        }
    }

    fn record_str(&mut self, field: &Field, value: &str) {
        if field.name() == "message" {
            self.message.push_str(value);
        } else {
            if !self.fields.is_empty() {
                self.fields.push(' ');
            }
            let _ = write!(&mut self.fields, "{}={}", field.name(), value);
        }
    }
}

struct AuraTracingSubscriber {
    log_path: Option<PathBuf>,
    file_lock: Mutex<()>,
    next_span_id: AtomicU64,
    max_level: Level,
}

impl AuraTracingSubscriber {
    fn new() -> Self {
        let log_path = std::env::var("LOCALAPPDATA").ok().map(|local| {
            let dir = PathBuf::from(local).join("AuraDesk").join("logs");
            let _ = fs::create_dir_all(&dir);
            dir.join("auradesk.log")
        });

        let max_level = if cfg!(debug_assertions) {
            Level::DEBUG
        } else {
            Level::INFO
        };

        Self {
            log_path,
            file_lock: Mutex::new(()),
            next_span_id: AtomicU64::new(1),
            max_level,
        }
    }

    fn write_line(&self, line: &str) {
        #[cfg(debug_assertions)]
        eprintln!("{}", line);

        let Some(path) = &self.log_path else {
            return;
        };
        let _guard = self.file_lock.lock().unwrap_or_else(|e| e.into_inner());
        if let Ok(meta) = fs::metadata(path) {
            if meta.len() >= MAX_LOG_FILE_BYTES {
                let prev = path.with_extension("log.prev");
                let _ = fs::remove_file(&prev);
                let _ = fs::rename(path, prev);
            }
        }
        if let Ok(mut f) = OpenOptions::new().create(true).append(true).open(path) {
            let _ = writeln!(f, "{}", line);
        }
    }
}

impl Subscriber for AuraTracingSubscriber {
    fn enabled(&self, metadata: &Metadata<'_>) -> bool {
        *metadata.level() <= self.max_level
    }

    fn new_span(&self, _span: &Attributes<'_>) -> Id {
        let id = self.next_span_id.fetch_add(1, Ordering::Relaxed).max(1);
        Id::from_u64(id)
    }

    fn record(&self, _span: &Id, _values: &Record<'_>) {}
    fn record_follows_from(&self, _span: &Id, _follows: &Id) {}

    fn event(&self, event: &Event<'_>) {
        if !self.enabled(event.metadata()) {
            return;
        }
        let mut visitor = MessageVisitor::new();
        event.record(&mut visitor);

        let ts = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .map(|d| d.as_secs())
            .unwrap_or(0);
        let level = event.metadata().level();
        let target = event.metadata().target();

        let line = if visitor.fields.is_empty() {
            format!("[{ts}] [{level}] [{target}] {}", visitor.message)
        } else {
            format!(
                "[{ts}] [{level}] [{target}] {} ({})",
                visitor.message, visitor.fields
            )
        };
        self.write_line(&line);
    }

    fn enter(&self, _span: &Id) {}
    fn exit(&self, _span: &Id) {}
}

/// Khởi tạo bộ ghi nhật ký `tracing` toàn cục (ghi tệp `%LOCALAPPDATA%\AuraDesk\logs\auradesk.log` + stderr ở bản debug).
pub fn init_logging() {
    let subscriber = AuraTracingSubscriber::new();
    let _ = tracing::subscriber::set_global_default(subscriber);
}
