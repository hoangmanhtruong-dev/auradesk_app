import { useEffect, useState } from 'react';
import { usePresetStore } from '@/stores/presetStore';
import { Card } from '@/components/common/Card';
import { Button } from '@/components/common/Button';
import { IconCheck, IconSparkles } from '@/components/common/Icons';
import { Dialog } from '@/components/common/Dialog';
import { omniWidgetOptions } from '@/components/personalization/OmniWidgetsControl';
import type { UserPreset } from '@/lib/api';
import { useCatalogStore } from '@/stores/catalogStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { t } from '@/i18n';

export function UserPresetsSection() {
  const {
    presets,
    isLoading,
    isSaving,
    message,
    error,
    fetchPresets,
    saveCurrentAsPreset,
    applyPreset,
    deletePreset,
    clearMessage,
  } = usePresetStore();

  const [showInput, setShowInput] = useState(false);
  const [name, setName] = useState('');
  const [includeWidgets, setIncludeWidgets] = useState(false);
  const [preview, setPreview] = useState<UserPreset | null>(null);
  const canUsePro = useLicenseStore((s) => s.tier !== 'Free');
  const { hasUndo, undoLastApply, isApplying } = useCatalogStore();
  const layout = preview?.desktop?.widgets;
  const bento = layout?.bento;
  const bentoWidgets = bento?.is_enabled ? [
    bento.flipclock_enabled && t('⏱️ Đồng hồ FlipClock Digital'),
    bento.weather_enabled && t('🌦️ Thời tiết thời gian thực'),
    bento.quick_note_enabled && t('📝 Quick Sticky Note (Ghi chú)'),
    bento.pomodoro_enabled && t('🍅 Đếm ngược Pomodoro Mini'),
  ].filter(Boolean) : [];
  const omniWidgets = omniWidgetOptions.filter(({ id }) => layout?.omni.active.includes(id)).map(({ label }) => label);

  useEffect(() => {
    void fetchPresets();
  }, [fetchPresets]);

  const handleSave = async () => {
    if (!name.trim()) return;
    if (!await saveCurrentAsPreset(name.trim(), canUsePro && includeWidgets)) return;
    setName('');
    setIncludeWidgets(false);
    setShowInput(false);
  };

  return (
    <>
      <Card
        title={t('Hồ sơ cá nhân (User Presets)')}
        subtitle={t('Lưu lại cấu hình tùy biến ưa thích của bạn để chuyển đổi 1 chạm')}
        icon={<IconSparkles width={16} height={16} />}
        className="mt-4"
        action={
          <div className="flex flex-wrap justify-end gap-2">
            <Button variant="secondary" size="sm" onClick={() => void undoLastApply()} disabled={!hasUndo || isApplying || isLoading}>
              {t('Hoàn tác lần cuối')}
            </Button>
            <Button
              variant="secondary"
              size="sm"
              onClick={() => setShowInput((v) => !v)}
              className="text-xs"
            >
              {t('+ Lưu cấu hình hiện tại')}
            </Button>
          </div>
        }
      >
        {/* Input box to create preset */}
        {showInput && (
          <div className="mb-4 flex flex-wrap items-center gap-2 rounded-xl border border-white/10 bg-white/[0.04] p-3">
            <input
              type="text"
              placeholder={t('Ví dụ: Ban ngày làm việc, Chơi game buổi tối...')}
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="flex-1 rounded-lg border border-white/15 bg-white/5 px-3 py-1.5 text-xs text-white placeholder-white/30 focus:border-[var(--accent)] focus:outline-none"
              autoFocus
            />
            <Button variant="primary" size="sm" onClick={handleSave} disabled={!name.trim() || isSaving}>
              {isSaving ? t('Đang lưu...') : t('Lưu Preset')}
            </Button>
            <Button variant="secondary" size="sm" onClick={() => setShowInput(false)}>
              {t('Hủy')}
            </Button>
            <label className="flex basis-full items-center gap-2 text-xs text-white/80">
              <input type="checkbox" checked={canUsePro && includeWidgets} disabled={!canUsePro || isSaving}
                onChange={(event) => setIncludeWidgets(event.target.checked)} />
              {t('Lưu cả bố cục widget (Pro)')}
            </label>
          </div>
        )}

        {/* Notifications */}
        {message && (
          <div className="mb-3 flex items-center justify-between rounded-lg border border-emerald-400/20 bg-emerald-400/10 px-3 py-2 text-xs text-emerald-300">
            <div className="flex items-center gap-2">
              <IconCheck width={14} height={14} />
              <span>{message}</span>
            </div>
            <button onClick={clearMessage} className="text-emerald-300/60 hover:text-emerald-200">✕</button>
          </div>
        )}

        {error && (
          <div className="mb-3 flex items-center justify-between rounded-lg border border-rose-400/20 bg-rose-400/10 px-3 py-2 text-xs text-rose-300">
            <span>{error}</span>
            <button onClick={clearMessage} className="text-rose-300/60 hover:text-rose-200">✕</button>
          </div>
        )}

        {/* Preset List */}
        {presets.length === 0 ? (
          <div className="rounded-xl border border-dashed border-white/10 p-6 text-center text-xs text-white/30">
            {t('Chưa có preset cá nhân nào. Hãy tùy chỉnh giao diện và bấm')} <span className="text-white/60">{t('"+ Lưu cấu hình hiện tại"')}</span> {t('để tạo preset đầu tiên của bạn!')}
          </div>
        ) : (
          <div className="grid gap-3 sm:grid-cols-2 md:grid-cols-3">
            {presets.map((preset) => (
              <div
                key={preset.id}
                className="flex flex-col justify-between rounded-xl border border-white/[0.08] bg-white/[0.02] p-3.5 transition-all hover:border-white/20 hover:bg-white/[0.04]"
              >
                <div>
                  <div className="flex items-center justify-between">
                    <h4 className="text-xs font-semibold text-white">
                      {preset.name} {preset.desktop && <span className="ml-1 text-violet-300">Pro</span>}
                    </h4>
                    <span
                      className="h-3 w-3 rounded-full border border-white/20"
                      style={{ backgroundColor: preset.accent_hex }}
                      title={t('Màu nhấn: {0}', preset.accent_hex)}
                    />
                  </div>
                  <div className="mt-1 flex items-center gap-2 text-[10px] text-white/40">
                    <span>{t('Chế độ')} {preset.theme_mode}</span>
                    <span>·</span>
                    <span className="truncate max-w-[120px]">{preset.wallpaper_path ? t('Có hình nền') : t('Hình nền gốc')}</span>
                  </div>
                </div>

                <div className="mt-3 flex items-center gap-2 border-t border-white/[0.06] pt-2.5">
                  <Button
                    variant="primary"
                    size="sm"
                    className="flex-1 py-1 text-[11px]"
                    onClick={() => {
                      clearMessage();
                      if (preset.desktop) setPreview(preset);
                      else void applyPreset(preset.id);
                    }}
                    disabled={isLoading || isApplying}
                  >
                    {preset.desktop ? t('Xem thay đổi') : t('Áp dụng')}
                  </Button>
                  <button
                    onClick={() => void deletePreset(preset.id)}
                    className="rounded-lg p-1 text-[11px] text-white/30 transition hover:bg-white/10 hover:text-rose-300"
                    title={t('Xóa preset này')}
                  >
                    ✕
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>
      {preview && (
        <Dialog labelledBy="desktop-profile-title" onClose={() => setPreview(null)} dismissible={!isLoading} className="max-h-[calc(100dvh-2rem)] max-w-lg overflow-y-auto p-5">
          <h2 id="desktop-profile-title" className="text-lg font-semibold text-white">{preview.name}</h2>
          <p className="mt-1 text-sm text-white/70">{t('Hồ sơ sẽ cập nhật giao diện và bố cục widget sau đây.')}</p>
          <dl className="mt-4 grid grid-cols-[auto_1fr] gap-x-4 gap-y-2 text-sm text-white">
            <dt>{t('Chế độ Windows')}</dt>
            <dd>{preview.theme_mode === 'Light' ? t('Chế độ sáng') : t('Chế độ tối')}</dd>
            <dt>{t('Màu nhấn')}</dt>
            <dd className="flex items-center gap-2">
              <span className="h-3 w-3 rounded-full" style={{ backgroundColor: preview.accent_hex }} />{preview.accent_hex}
            </dd>
            <dt>{t('Hình nền')}</dt>
            <dd className="break-all">{preview.wallpaper_path.split(/[\\/]/).pop() || t('Hình nền gốc')}</dd>
            <dt>{t('Con trỏ')}</dt><dd>{t('Dùng bộ con trỏ đã lưu')}</dd>
            <dt>OmniWidget</dt><dd>{omniWidgets.join(', ') || t('Tắt toàn bộ')}</dd>
            <dt>Bento</dt><dd>{bento?.is_enabled ? bentoWidgets.join(', ') || t('Đang bật') : t('Tắt toàn bộ')}</dd>
          </dl>
          {!canUsePro && <p className="mt-3 text-sm text-violet-200">{t('Hồ sơ desktop yêu cầu AuraDesk Pro.')}</p>}
          {error && <p role="alert" className="mt-3 text-sm text-rose-200">{error}</p>}
          <div className="mt-5 flex justify-end gap-2">
            <Button variant="secondary" size="sm" disabled={isLoading} onClick={() => setPreview(null)}>{t('Đóng')}</Button>
            <Button variant="primary" size="sm" disabled={!canUsePro || isLoading || isApplying} onClick={async () => {
              if (await applyPreset(preview.id)) setPreview(null);
            }}>{t('Áp dụng hồ sơ')}</Button>
          </div>
        </Dialog>
      )}
    </>
  );
}
