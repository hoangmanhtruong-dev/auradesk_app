import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import { getVersion } from '@tauri-apps/api/app';
import logoUrl from '@/assets/auradesk-logo.png';
import { Card } from '@/components/common/Card';
import { Dialog } from '@/components/common/Dialog';
import { IconAlertTriangle, IconHardDrive, IconMonitor, IconShield, IconSparkles } from '@/components/common/Icons';
import { PUBLISHER_NAME } from '@/components/onboarding/OnboardingDialog';
import {
  settingsOpenFolder,
  settingsOpenLink,
  settingsWipeUserData,
  startupGetStatus,
  startupSetEnabled,
  type SettingsFolder,
  type SettingsLink,
  type StartupStatus,
} from '@/lib/api';
import { isTauri } from '@/lib/env';
import { useAppSettingsStore } from '@/stores/appSettingsStore';
import { useSmartContextStore } from '@/stores/smartContextStore';
import { toast } from '@/stores/toastStore';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import { useWeatherStore } from '@/stores/weatherStore';
import { t, readLanguagePreference, storeLanguagePreference, type LanguagePreference } from '@/i18n';

const WIPE_PHRASE = t('XÓA');

function errorText(err: unknown) {
  return err instanceof Error ? err.message : String(err);
}

async function openLink(target: SettingsLink) {
  try {
    await settingsOpenLink(target);
  } catch (err) {
    toast.error(errorText(err));
  }
}

async function openFolder(kind: SettingsFolder) {
  try {
    await settingsOpenFolder(kind);
  } catch (err) {
    toast.error(errorText(err));
  }
}

// ===== Thành phần dùng chung =====

interface SwitchProps {
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
  label: string;
}

export function Switch({ checked, onChange, disabled, label }: SwitchProps) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      className={`relative h-6 w-11 shrink-0 rounded-full border transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:cursor-not-allowed disabled:opacity-45 ${
        checked ? 'border-transparent bg-[var(--accent)]' : 'border-white/15 bg-white/[0.08]'
      }`}
    >
      <span
        className={`absolute top-1/2 h-4 w-4 -translate-y-1/2 rounded-full bg-white shadow transition-[left] ${
          checked ? 'left-[22px]' : 'left-[3px]'
        }`}
      />
    </button>
  );
}

function SettingRow({
  title,
  description,
  control,
  children,
}: {
  title: string;
  description?: ReactNode;
  control?: ReactNode;
  children?: ReactNode;
}) {
  return (
    <div className="border-t border-white/[0.06] py-3.5 first:border-t-0 first:pt-0 last:pb-0">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0">
          <div className="text-[13px] font-medium text-white/85">{title}</div>
          {description && <div className="mt-0.5 text-[12px] leading-[18px] text-white/50">{description}</div>}
        </div>
        {control}
      </div>
      {children}
    </div>
  );
}

function LinkButton({ onClick, children }: { onClick: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="rounded-md text-[12px] font-medium text-[var(--accent)] underline-offset-2 hover:underline"
    >
      {children}
    </button>
  );
}

// ===== Chung =====

export function SettingsGeneral() {
  const closeToTray = useAppSettingsStore((s) => s.settings?.close_to_tray ?? true);
  const loadSettings = useAppSettingsStore((s) => s.load);
  const updateSettings = useAppSettingsStore((s) => s.update);
  const [startup, setStartup] = useState<StartupStatus | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!isTauri) return;
    void loadSettings().catch(() => undefined);
    void startupGetStatus().then(setStartup).catch(() => setStartup(null));
  }, [loadSettings]);

  const changeCloseBehavior = async (next: boolean) => {
    try {
      await updateSettings({ close_to_tray: next });
    } catch (err) {
      toast.error(t('Không lưu được cài đặt: {0}', errorText(err)));
    }
  };

  const languagePref = useAppSettingsStore((s) => s.settings?.language) ?? readLanguagePreference();

  const changeLanguage = async (next: LanguagePreference) => {
    if (next === languagePref) return;
    try {
      // Lưu ở backend trước (menu khay đổi ngôn ngữ ngay), rồi tải lại giao diện với ngôn ngữ mới.
      await updateSettings({ language: next });
    } catch (err) {
      toast.error(t('Không lưu được cài đặt: {0}', errorText(err)));
      return;
    }
    storeLanguagePreference(next);
    window.location.reload();
  };

  const changeStartup = async (next: boolean) => {
    setBusy(true);
    try {
      const status = await startupSetEnabled(next);
      setStartup(status);
      if (next && !status.enabled && status.locked_by_user) {
        toast.info(t('Windows đang chặn AuraDesk khởi động cùng hệ thống. Bật lại trong Windows Settings › Ứng dụng › Khởi động.'));
      }
    } catch (err) {
      toast.error(errorText(err));
    } finally {
      setBusy(false);
    }
  };

  const startupDescription = !startup?.supported
    ? t('Chỉ khả dụng ở bản cài đặt từ Microsoft Store.')
    : startup.locked_by_policy
      ? t('Tổ chức của bạn đang quản lý cài đặt này.')
      : startup.locked_by_user
        ? (
          <>
            {t('Đã bị tắt trong Windows Settings.')}{' '}
            <LinkButton onClick={() => void openLink('startup_settings')}>{t('Mở cài đặt Khởi động')}</LinkButton>
          </>
        )
        : t('AuraDesk chạy ẩn dưới khay hệ thống sau khi bạn đăng nhập Windows.');

  return (
    <Card title={t('Chung')} icon={<IconMonitor width={16} height={16} />}>
      <SettingRow title={t('Ngôn ngữ')} description={t('Áp dụng cho giao diện, menu khay và hộp thoại của AuraDesk.')}>
        <div className="mt-2.5 flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5" role="radiogroup" aria-label={t('Ngôn ngữ')}>
          {(
            [
              { value: 'system', label: t('Theo Windows') },
              { value: 'vi', label: 'Tiếng Việt' },
              { value: 'en', label: 'English' },
            ] as const
          ).map((opt) => (
            <button
              key={opt.value}
              type="button"
              role="radio"
              aria-checked={languagePref === opt.value}
              onClick={() => void changeLanguage(opt.value)}
              className={`flex-1 rounded-md px-3 py-1.5 text-[12px] font-medium transition ${
                languagePref === opt.value ? 'bg-white/10 text-white' : 'text-white/50 hover:text-white/80'
              }`}
            >
              {opt.label}
            </button>
          ))}
        </div>
      </SettingRow>
      <SettingRow
        title={t('Khởi động cùng Windows')}
        description={startupDescription}
        control={
          <Switch
            label={t('Khởi động cùng Windows')}
            checked={startup?.enabled ?? false}
            disabled={busy || !startup?.supported || startup.locked_by_policy || startup.locked_by_user}
            onChange={(next) => void changeStartup(next)}
          />
        }
      />
      <SettingRow
        title={t('Khi đóng cửa sổ')}
        description={t('Chạy dưới khay giúp tự động hóa (thời tiết, theo ứng dụng) tiếp tục hoạt động.')}
      >
        <div className="mt-2.5 flex rounded-lg border border-white/[0.08] bg-white/[0.02] p-0.5" role="radiogroup" aria-label={t('Khi đóng cửa sổ')}>
          {[
            { value: true, label: t('Ẩn xuống khay hệ thống') },
            { value: false, label: t('Thoát hẳn AuraDesk') },
          ].map((opt) => (
            <button
              key={String(opt.value)}
              type="button"
              role="radio"
              aria-checked={closeToTray === opt.value}
              onClick={() => closeToTray !== opt.value && void changeCloseBehavior(opt.value)}
              className={`flex-1 rounded-md px-3 py-1.5 text-[12px] font-medium transition ${
                closeToTray === opt.value ? 'bg-white/10 text-white' : 'text-white/50 hover:text-white/80'
              }`}
            >
              {opt.label}
            </button>
          ))}
        </div>
      </SettingRow>
    </Card>
  );
}

// ===== Quyền riêng tư =====

export function SettingsPrivacy() {
  const config = useSmartContextStore((s) => s.config);
  const fetchSmartConfig = useSmartContextStore((s) => s.fetchConfig);
  const toggleAppProfiles = useSmartContextStore((s) => s.toggleAppProfiles);
  const toggleGameMode = useSmartContextStore((s) => s.toggleGameMode);
  const toggleOledCare = useSmartContextStore((s) => s.toggleOledCare);
  const weatherConfig = useWeatherThemeStore((s) => s.config);
  const fetchWeatherConfig = useWeatherThemeStore((s) => s.fetchConfig);
  const updateWeatherConfig = useWeatherThemeStore((s) => s.updateConfig);

  useEffect(() => {
    void fetchSmartConfig();
    void fetchWeatherConfig();
  }, [fetchSmartConfig, fetchWeatherConfig]);

  const run = (task: Promise<void>) =>
    void task.catch((err) => toast.error(t('Không lưu được cài đặt: {0}', errorText(err))));

  return (
    <Card
      title={t('Quyền riêng tư & tự động hóa')}
      subtitle={t('Mọi xử lý diễn ra trên máy bạn. Các tính năng đọc hoạt động hệ thống đều tắt cho đến khi bạn bật.')}
      icon={<IconShield width={16} height={16} />}
    >
      <SettingRow
        title={t('Giao diện theo ứng dụng')}
        description={t('Đọc tên ứng dụng đang mở (VD: code.exe) để đổi bộ phối theo hồ sơ bạn đặt.')}
        control={
          <Switch label={t('Giao diện theo ứng dụng')} checked={config.app_profiles_enabled} onChange={(v) => run(toggleAppProfiles(v))} />
        }
      />
      <SettingRow
        title={t('Chế độ chơi game')}
        description={t('Phát hiện ứng dụng toàn màn hình để ẩn Dynamic Island và tạm dừng hiệu ứng.')}
        control={<Switch label={t('Chế độ chơi game')} checked={config.game_mode_enabled} onChange={(v) => run(toggleGameMode(v))} />}
      />
      <SettingRow
        title={t('Bảo vệ màn hình OLED')}
        description={t('Đọc thời gian không thao tác để tạm ẩn biểu tượng desktop, tránh lưu ảnh.')}
        control={<Switch label={t('Bảo vệ màn hình OLED')} checked={config.oled_care_enabled} onChange={(v) => run(toggleOledCare(v))} />}
      />
      <SettingRow
        title={t('Tự đổi giao diện theo thời tiết')}
        description={t('Gửi tọa độ thành phố bạn chọn tới MET Norway theo chu kỳ để lấy thời tiết.')}
        control={
          <Switch
            label={t('Tự đổi giao diện theo thời tiết')}
            checked={weatherConfig?.auto_apply ?? false}
            disabled={!weatherConfig}
            onChange={(v) => run(updateWeatherConfig({ auto_apply: v }))}
          />
        }
      />
    </Card>
  );
}

// ===== Dữ liệu =====

export function SettingsData() {
  const [wipeOpen, setWipeOpen] = useState(false);
  const [phrase, setPhrase] = useState('');
  const [wiping, setWiping] = useState(false);

  const wipe = async () => {
    setWiping(true);
    try {
      const report = await settingsWipeUserData('XOA_DU_LIEU');
      try {
        Object.keys(window.localStorage)
          .filter((k) => k.startsWith('auradesk.'))
          .forEach((k) => window.localStorage.removeItem(k));
      } catch {
        // Bỏ qua: chỉ là tùy chọn hiển thị.
      }
      toast.success(
        report.failed.length > 0
          ? t('Đã khôi phục Windows; còn {0} mục chưa xóa được. AuraDesk sẽ thoát.', report.failed.length)
          : t('Đã khôi phục Windows và xóa dữ liệu AuraDesk. Ứng dụng sẽ thoát.')
      );
      setWipeOpen(false);
    } catch (err) {
      toast.error(errorText(err));
    } finally {
      setWiping(false);
    }
  };

  return (
    <Card title={t('Dữ liệu')} icon={<IconHardDrive width={16} height={16} />}>
      <SettingRow title={t('Thư mục')} description={t('Cấu hình, bản sao lưu, nhật ký và tài sản đang dùng (hình nền, con trỏ, âm thanh).')}>
        <div className="mt-2.5 flex flex-wrap gap-2">
          {(
            [
              { kind: 'data', label: t('Dữ liệu & sao lưu') },
              { kind: 'logs', label: t('Nhật ký (log)') },
              { kind: 'assets', label: t('Tài sản đang dùng') },
            ] as const
          ).map((f) => (
            <button
              key={f.kind}
              type="button"
              disabled={!isTauri}
              onClick={() => void openFolder(f.kind)}
              className="rounded-lg border border-white/10 bg-white/[0.04] px-3 py-1.5 text-[12px] text-white/75 transition hover:bg-white/[0.08] hover:text-white disabled:opacity-45"
            >
              {f.label}
            </button>
          ))}
        </div>
      </SettingRow>
      <SettingRow
        title={t('Gỡ sạch dữ liệu AuraDesk')}
        description={t('Khôi phục Windows về trạng thái ban đầu rồi xóa toàn bộ cấu hình, sao lưu và tài sản. Nên làm trước khi gỡ cài đặt — Windows không tự dọn các mục này.')}
        control={
          <button
            type="button"
            disabled={!isTauri}
            onClick={() => {
              setPhrase('');
              setWipeOpen(true);
            }}
            className="shrink-0 rounded-lg border border-rose-400/30 bg-rose-500/10 px-3 py-1.5 text-[12px] font-medium text-rose-200 transition hover:bg-rose-500/20 disabled:opacity-45"
          >
            {t('Gỡ dữ liệu…')}
          </button>
        }
      />

      {wipeOpen && (
        <Dialog labelledBy="wipe-title" onClose={() => setWipeOpen(false)} dismissible={!wiping} className="max-w-md p-6">
          <div className="flex items-center gap-2 text-rose-200">
            <IconAlertTriangle width={18} height={18} />
            <h3 id="wipe-title" className="text-base font-semibold text-white">
              {t('Gỡ sạch dữ liệu AuraDesk?')}
            </h3>
          </div>
          <ul className="mt-3 list-disc space-y-1 pl-5 text-[12px] leading-[18px] text-white/60">
            <li>{t('Windows được khôi phục về Baseline (hình nền, màu, con trỏ, âm thanh, icon thư mục).')}</li>
            <li>{t('Xóa preset, cấu hình, bản sao lưu và tài sản trong %USERPROFILE%\\.auradesk.')}</li>
            <li>{t('Không thể hoàn tác. AuraDesk sẽ tự thoát sau khi xong.')}</li>
          </ul>
          <label className="mt-4 block text-[12px] text-white/60">
            {t('Nhập {0} để xác nhận', WIPE_PHRASE)}
            <input
              data-autofocus
              value={phrase}
              onChange={(e) => setPhrase(e.target.value)}
              disabled={wiping}
              className="mt-1.5 w-full rounded-lg border border-white/15 bg-white/5 px-3 py-2 text-sm text-white focus:border-rose-300/60 focus:outline-none"
            />
          </label>
          <div className="mt-5 flex justify-end gap-2">
            <button
              type="button"
              onClick={() => setWipeOpen(false)}
              disabled={wiping}
              className="rounded-lg px-3 py-2 text-xs font-medium text-white/60 transition hover:bg-white/[0.06] hover:text-white"
            >
              {t('Hủy')}
            </button>
            <button
              type="button"
              disabled={wiping || phrase.trim().toUpperCase() !== WIPE_PHRASE}
              onClick={() => void wipe()}
              className="rounded-lg bg-rose-500 px-4 py-2 text-xs font-semibold text-white transition hover:bg-rose-400 disabled:cursor-not-allowed disabled:opacity-45"
            >
              {wiping ? t('Đang khôi phục và xóa…') : t('Gỡ dữ liệu')}
            </button>
          </div>
        </Dialog>
      )}
    </Card>
  );
}

// ===== Giới thiệu =====

export function SettingsAbout({ onReplayOnboarding }: { onReplayOnboarding: () => void }) {
  const [version, setVersion] = useState<string | null>(null);
  const weatherAttribution = useWeatherStore((s) => s.attribution) || 'MET Norway (met.no) · CC BY 4.0';

  useEffect(() => {
    if (isTauri) void getVersion().then(setVersion).catch(() => setVersion(null));
  }, []);

  return (
    <Card title={t('Giới thiệu')} icon={<IconSparkles width={16} height={16} />}>
      <div className="flex items-center gap-3">
        <img src={logoUrl} alt="" width={44} height={44} className="rounded-xl" />
        <div>
          <div className="text-sm font-semibold text-white">AuraDesk{version ? ` ${version}` : ''}</div>
          <div className="text-[12px] text-white/50">{t('Phát hành bởi')} {PUBLISHER_NAME}</div>
        </div>
      </div>

      <div className="mt-4 flex flex-wrap gap-x-4 gap-y-1.5">
        <LinkButton onClick={() => void openLink('store')}>{t('Trang Microsoft Store')}</LinkButton>
        <LinkButton onClick={() => void openLink('store_review')}>{t('Đánh giá AuraDesk')}</LinkButton>
        <LinkButton onClick={onReplayOnboarding}>{t('Xem lại giới thiệu')}</LinkButton>
      </div>

      <div className="mt-4 space-y-1.5 border-t border-white/[0.06] pt-3 text-[11px] leading-[17px] text-white/45">
        <p>
          {t('Dữ liệu thời tiết:')} {weatherAttribution} ·{' '}
          <LinkButton onClick={() => void openLink('cc_by')}>{t('Giấy phép')}</LinkButton> ·{' '}
          <LinkButton onClick={() => void openLink('met_terms')}>{t('Điều khoản MET')}</LinkButton>
        </p>
        <p>{t('Dữ liệu thành phố: GeoNames.org, giấy phép CC BY 4.0 (đã lọc và rút gọn).')}</p>
        <p>{t('Hình nền, con trỏ và biểu tượng: tác phẩm procedural do AuraDesk tạo, giấy phép CC0-1.0.')}</p>
      </div>
    </Card>
  );
}
