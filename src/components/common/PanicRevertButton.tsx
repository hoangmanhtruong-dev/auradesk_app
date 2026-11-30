import { useEffect, useRef, useState } from 'react';
import { Button } from '@/components/common/Button';
import { IconAlertTriangle, IconRefresh, IconShield } from '@/components/common/Icons';
import { useTauri } from '@/hooks/useTauri';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLibraryPrefsStore } from '@/stores/libraryPrefsStore';
import { isTauri } from '@/lib/env';
import { appInit, appResetBaseline } from '@/lib/api';
import type { AppInitResponse, RestoreReport } from '@/lib/api';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { localeTag, t } from '@/i18n';

type RevertStatus = 'idle' | 'working' | 'success' | 'error';

function formatWhen(value: string): string {
  if (!value) return t('không rõ');
  const seconds = /^\d+$/.test(value) ? Number(value) * 1000 : value;
  const date = new Date(seconds);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString(localeTag);
}

function describeReport(report: RestoreReport): string {
  if (report.success) {
    return t('Đã khôi phục {0} nhóm trạng thái.', report.restored_items.length);
  }
  return t('Khôi phục một phần: {0}', report.failed_items.join('; '));
}

export function PanicRevertButton() {
  const { panicRevert } = useTauri();
  const { undoLastApply, hasUndo, checkHasUndo } = useCatalogStore();

  const [armed, setArmed] = useState(false);
  const [status, setStatus] = useState<RevertStatus>('idle');
  const [message, setMessage] = useState('');
  const [details, setDetails] = useState<string[]>([]);
  const disarmTimer = useRef<number | null>(null);

  const [baseline, setBaseline] = useState<AppInitResponse | null>(null);
  const [resetOpen, setResetOpen] = useState(false);
  const [resetConfirm, setResetConfirm] = useState('');
  const [resetBusy, setResetBusy] = useState(false);

  useEffect(() => {
    void checkHasUndo();
    if (isTauri) {
      appInit()
        .then(setBaseline)
        .catch(() => setBaseline(null));
    }
    return () => {
      if (disarmTimer.current) window.clearTimeout(disarmTimer.current);
    };
  }, [checkHasUndo]);

  const handleUndo = async () => {
    setStatus('working');
    setDetails([]);
    try {
      const report = await undoLastApply();
      if (!report) {
        setStatus('error');
        setMessage(t('Hoàn tác thất bại: không nhận được báo cáo khôi phục.'));
        return;
      }
      setStatus(report.success ? 'success' : 'error');
      setMessage(report.success ? t('Đã hoàn tác (Undo) về trạng thái trước đó.') : describeReport(report));
      setDetails(report.failed_items);
      await checkHasUndo();
    } catch (err) {
      setStatus('error');
      setMessage(t('Hoàn tác thất bại: {0}', String(err)));
    }
  };

  const handlePanicRevert = async () => {
    if (!armed) {
      setArmed(true);
      setStatus('idle');
      if (disarmTimer.current) window.clearTimeout(disarmTimer.current);
      disarmTimer.current = window.setTimeout(() => setArmed(false), 5000);
      return;
    }

    if (disarmTimer.current) window.clearTimeout(disarmTimer.current);
    setArmed(false);

    if (!isTauri) {
      setStatus('error');
      setMessage(t('Chế độ xem trước: cần chạy "npm run tauri dev" để hoàn nguyên hệ thống.'));
      return;
    }

    setStatus('working');
    setDetails([]);
    try {
      const report = await panicRevert();
      setStatus(report.success ? 'success' : 'error');
      setMessage(
        report.success
          ? t('Đã khôi phục toàn bộ hệ thống về snapshot ban đầu (Baseline).')
          : describeReport(report),
      );
      setDetails(report.failed_items);
      if (report.success) useLibraryPrefsStore.getState().setActiveCollection(null);
      await checkHasUndo();
      void syncAfterSystemApply({ skipAutoHooks: true });
      appInit().then(setBaseline).catch(() => undefined);
    } catch (error) {
      setStatus('error');
      setMessage(t('Khôi phục thất bại: {0}', String(error)));
    }
  };

  const handleResetBaseline = async () => {
    if (resetConfirm !== 'RESET_BASELINE') return;
    setResetBusy(true);
    setStatus('working');
    setDetails([]);
    try {
      const next = await appResetBaseline('RESET_BASELINE');
      setBaseline(next);
      setResetConfirm('');
      setResetOpen(false);
      setStatus('success');
      setMessage(
        t('Đã đặt lại Baseline (schema v{0}). Bản cũ được lưu thành tệp .bak.json.', next.baseline_version),
      );
      await checkHasUndo();
    } catch (error) {
      setStatus('error');
      setMessage(t('Đặt lại Baseline thất bại: {0}', String(error)));
    } finally {
      setResetBusy(false);
    }
  };

  const baselineWarning =
    baseline !== null && baseline.backup_exists && baseline.baseline_legacy;

  return (
    <div className="relative overflow-hidden rounded-2xl border border-red-500/15 bg-gradient-to-r from-red-500/[0.07] via-[#101014] to-[#101014] p-5">
      <div className="pointer-events-none absolute -left-10 -top-16 h-40 w-40 rounded-full bg-red-500/10 blur-3xl" />
      <div className="relative flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex items-start gap-3.5">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-red-500/20 bg-red-500/10 text-red-400">
            <IconAlertTriangle width={19} height={19} />
          </div>
          <div>
            <h2 className="flex items-center gap-2 text-sm font-semibold text-white">
              {t('Khôi phục an toàn (Undo & Panic Revert)')}
              <span className="rounded-full border border-white/[0.08] bg-white/[0.04] px-1.5 py-0.5 text-[9px] font-medium uppercase tracking-wide text-white/30">
                HKCU Only
              </span>
            </h2>
            <p className="mt-1 max-w-xl text-[11px] leading-5 text-white/35">
              {t('Hỗ trợ hoàn tác (Undo) ngay bước vừa áp dụng hoặc khôi phục 100% nguyên trạng ban đầu (Baseline).')}
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          {hasUndo && (
            <Button
              variant="secondary"
              onClick={() => void handleUndo()}
              disabled={status === 'working'}
              className="text-xs border-white/20 bg-white/10 hover:bg-white/20"
            >
              {t('↩ Hoàn tác (Undo)')}
            </Button>
          )}

          <Button
            variant="danger"
            onClick={() => void handlePanicRevert()}
            disabled={status === 'working'}
            icon={
              <IconRefresh
                width={15}
                height={15}
                className={status === 'working' ? 'animate-spin' : ''}
              />
            }
            className={`shrink-0 ${armed ? 'ring-1 ring-red-400/50' : ''}`}
          >
            {status === 'working'
              ? t('Đang khôi phục...')
              : armed
                ? t('Xác nhận hoàn nguyên gốc?')
                : t('Khôi phục gốc (Panic Revert)')}
          </Button>
        </div>
      </div>

      {baselineWarning && (
        <div className="relative mt-3 rounded-lg border border-amber-400/20 bg-amber-400/10 px-3 py-2 text-[11px] leading-5 text-amber-200/80">
          {t('Baseline hiện tại thuộc schema cũ (v')}{baseline?.baseline_version}{t(') nên không thể khôi phục Accent Explorer, Lock Screen, HideIcons và âm thanh hệ thống. Hãy đưa Windows về trạng thái gốc rồi đặt lại Baseline bên dưới.')}
        </div>
      )}

      {status !== 'idle' && status !== 'working' && (
        <div
          className={`relative mt-3 rounded-lg border px-3 py-2 text-[11px] ${
            status === 'success'
              ? 'border-emerald-400/20 bg-emerald-400/10 text-emerald-300'
              : 'border-red-400/20 bg-red-400/10 text-red-300'
          }`}
        >
          <div className="flex items-center gap-2">
            {status === 'success' ? (
              <IconShield width={13} height={13} />
            ) : (
              <IconAlertTriangle width={13} height={13} />
            )}
            {message}
          </div>
          {details.length > 0 && (
            <ul className="mt-1.5 list-inside list-disc space-y-0.5 pl-1 text-[10px] text-red-200/70">
              {details.map((item) => (
                <li key={item}>{item}</li>
              ))}
            </ul>
          )}
        </div>
      )}

      {armed && status === 'idle' && (
        <p className="relative mt-3 text-[10px] text-red-300/60">
          {t('Nhấn lần nữa trong 5 giây để xác nhận khôi phục về ngày đầu tiên mở app.')}
        </p>
      )}

      <div className="relative mt-3 border-t border-white/[0.06] pt-3 text-[10px] text-white/35">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span>
            {baseline?.backup_exists
              ? t('Baseline schema v{0} · tạo lúc {1}', baseline.baseline_version, formatWhen(baseline.baseline_created_at))
              : t('Chưa có Baseline trên máy này')}
          </span>
          <button
            type="button"
            onClick={() => {
              setResetOpen((open) => !open);
              setResetConfirm('');
            }}
            className="rounded-md border border-white/10 bg-white/[0.03] px-2 py-1 text-[10px] text-white/45 transition hover:bg-white/[0.07] hover:text-white/70"
          >
            {resetOpen ? t('Đóng công cụ Baseline') : t('Đặt lại Baseline…')}
          </button>
        </div>

        {resetOpen && (
          <div className="mt-2.5 rounded-lg border border-amber-400/15 bg-amber-400/[0.04] p-3">
            <p className="leading-5 text-amber-200/70">
              {t('Chỉ dùng khi Windows đang ở trạng thái gốc mong muốn. Baseline hiện tại sẽ được lưu thành tệp')} <span className="font-mono">backup_state.&lt;timestamp&gt;.bak.json</span> {t('và Undo sẽ bị xóa.')}
            </p>
            <div className="mt-2 flex flex-wrap items-center gap-2">
              <input
                value={resetConfirm}
                onChange={(event) => setResetConfirm(event.target.value)}
                placeholder={t('Nhập RESET_BASELINE để xác nhận')}
                spellCheck={false}
                className="min-w-[220px] flex-1 rounded-md border border-white/10 bg-black/30 px-2 py-1.5 font-mono text-[10px] text-white/80 outline-none placeholder:text-white/25 focus:border-amber-400/40"
              />
              <Button
                variant="secondary"
                disabled={resetConfirm !== 'RESET_BASELINE' || resetBusy || status === 'working'}
                onClick={() => void handleResetBaseline()}
                className="border-amber-400/25 bg-amber-400/10 text-[10px] text-amber-200 hover:bg-amber-400/20"
              >
                {resetBusy ? t('Đang chụp lại…') : t('Xác nhận đặt lại')}
              </Button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
