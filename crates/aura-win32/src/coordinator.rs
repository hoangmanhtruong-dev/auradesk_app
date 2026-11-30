use std::sync::atomic::{AtomicU8, AtomicU64, Ordering};
use crate::{AuraWin32Error, Result};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TransactionState {
    Idle = 0,
    Applying = 1,
    Reverting = 2,
    Syncing = 3,
}

impl TransactionState {
    pub fn name(&self) -> &'static str {
        match self {
            Self::Idle => "Idle",
            Self::Applying => "Applying",
            Self::Reverting => "Reverting",
            Self::Syncing => "Syncing",
        }
    }
}

pub struct Coordinator {
    state: AtomicU8,
    manual_generation: AtomicU64,
}

pub struct TransactionGuard<'a> {
    coordinator: &'a Coordinator,
}

impl<'a> Drop for TransactionGuard<'a> {
    fn drop(&mut self) {
        self.coordinator.state.store(TransactionState::Idle as u8, Ordering::SeqCst);
    }
}

impl Coordinator {
    pub fn new() -> Self {
        Self {
            state: AtomicU8::new(TransactionState::Idle as u8),
            manual_generation: AtomicU64::new(0),
        }
    }

    pub fn current_state(&self) -> TransactionState {
        match self.state.load(Ordering::SeqCst) {
            1 => TransactionState::Applying,
            2 => TransactionState::Reverting,
            3 => TransactionState::Syncing,
            _ => TransactionState::Idle,
        }
    }

    pub fn acquire(&self, target_state: TransactionState) -> Result<TransactionGuard<'_>> {
        let guard = self.acquire_automatic(target_state)?;
        if matches!(target_state, TransactionState::Applying | TransactionState::Reverting) {
            self.manual_generation.fetch_add(1, Ordering::SeqCst);
        }
        Ok(guard)
    }

    pub fn manual_generation(&self) -> u64 {
        self.manual_generation.load(Ordering::SeqCst)
    }

    pub fn acquire_automatic(&self, target_state: TransactionState) -> Result<TransactionGuard<'_>> {
        if target_state == TransactionState::Idle {
            return Err(AuraWin32Error::InvalidState("Cannot acquire Idle state".into()));
        }
        let prev = self.state.compare_exchange(
            TransactionState::Idle as u8,
            target_state as u8,
            Ordering::SeqCst,
            Ordering::SeqCst,
        );
        match prev {
            Ok(_) => Ok(TransactionGuard { coordinator: self }),
            Err(busy) => {
                let busy_state = match busy {
                    1 => TransactionState::Applying,
                    2 => TransactionState::Reverting,
                    3 => TransactionState::Syncing,
                    _ => TransactionState::Idle,
                };
                Err(AuraWin32Error::CoordinatorConflict(format!(
                    "System is busy with action: {}",
                    busy_state.name()
                )))
            }
        }
    }
}

impl Default for Coordinator {
    fn default() -> Self {
        Self::new()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_acquire_and_release() {
        let coord = Coordinator::new();
        assert_eq!(coord.current_state(), TransactionState::Idle);

        {
            let guard = coord.acquire(TransactionState::Applying);
            assert!(guard.is_ok());
            assert_eq!(coord.current_state(), TransactionState::Applying);

            // Second acquire must fail
            let err = coord.acquire(TransactionState::Reverting);
            assert!(err.is_err());
        }

        // Dropped guard releases to Idle
        assert_eq!(coord.current_state(), TransactionState::Idle);
    }
}
