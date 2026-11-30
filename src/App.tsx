import { lazy, Suspense, useEffect, useState } from 'react';
import type { CSSProperties } from 'react';
import { listen } from '@tauri-apps/api/event';
import { AccentColorPicker } from '@/components/theme/AccentColorPicker';
import { ThemePicker } from '@/components/theme/ThemePicker';
import { WallpaperPreview } from '@/components/theme/WallpaperPreview';
import { LiveDesktopPreview } from '@/components/theme/LiveDesktopPreview';
import { ChameleonCard } from '@/components/personalization/ChameleonCard';
import { SoundSchemeCard } from '@/components/personalization/SoundSchemeCard';
import { LockScreenSyncCard } from '@/components/personalization/LockScreenSyncCard';
import { SmartContextSection } from '@/components/personalization/SmartContextSection';
import { UserPresetsSection } from '@/components/preset/UserPresetsSection';
import { LicenseStatus } from '@/components/store/LicenseStatus';
import { PanicRevertButton } from '@/components/common/PanicRevertButton';
import {
  SettingsAbout,
  SettingsData,
  SettingsGeneral,
  SettingsPrivacy,
} from '@/components/settings/SettingsSections';
import { Hero } from '@/components/layout/Hero';
import { NAV_ITEMS, Sidebar } from '@/components/layout/Sidebar';
import type { NavId } from '@/components/layout/Sidebar';
import { TopBar } from '@/components/layout/TopBar';
import { OnboardingDialog, shouldShowOnboarding } from '@/components/onboarding/OnboardingDialog';
import { useTheme } from '@/hooks/useTheme';
import { useWeatherStore } from '@/stores/weatherStore';
import { useWeatherThemeStore } from '@/stores/weatherThemeStore';
import { useLicenseStore } from '@/stores/licenseStore';
import { useSmartContextStore } from '@/stores/smartContextStore';
import { appInit, automationStatus, type AutomationStatus, type WeatherResponse } from '@/lib/api';
import { useAppSettingsStore } from '@/stores/appSettingsStore';
import { ThemeScheduleCard } from '@/components/theme/ThemeScheduleCard';
import { Toaster } from '@/components/common/Toaster';
import { isTauri } from '@/lib/env';
import { setLibraryBaseDir } from '@/lib/libraryUrl';
import { syncAfterSystemApply } from '@/lib/postApplySync';
import { t, translateBackendMessage, hasStoredLanguagePreference, storeLanguagePreference } from '@/i18n';
import './workspace.css';

// Code-splitting các tab nặng để giảm RAM & thời gian khởi động ban đầu
const WeatherCard = lazy(() => import('@/components/weather/WeatherCard').then((m) => ({ default: m.WeatherCard })));
const DynamicWeatherSection = lazy(() => import('@/components/weather/DynamicWeatherSection').then((m) => ({ default: m.DynamicWeatherSection })));
const OfflineGallery = lazy(() => import('@/components/gallery/OfflineGallery').then((m) => ({ default: m.OfflineGallery })));
const DesktopWidgetsSection = lazy(() => import('@/components/personalization/DesktopWidgetsSection').then((m) => ({ default: m.DesktopWidgetsSection })));
const AuraStudioSection = lazy(() => import('@/components/personalization/AuraStudioSection').then((m) => ({ default: m.AuraStudioSection })));
const CloudCacheManager = lazy(() => import('@/components/cloud/CloudCacheManager').then((m) => ({ default: m.CloudCacheManager })));

function automationMessage(status: AutomationStatus): string {
  switch (status.source) {
    case 'app': return t('Đang dùng quy tắc ứng dụng · {0}', status.label ?? '');
    case 'schedule': return status.label
      ? t('Lịch Sáng/Tối đã áp dụng {0}.', status.label)
      : t('Lịch Sáng/Tối đã chuyển chế độ Windows.');
    case 'manual': return t('Đang giữ thay đổi mới nhất của desktop.');
    case 'restored': return t('Hồ sơ theo ứng dụng đã khôi phục giao diện trước đó.');
    case 'schedule_fallback': return t('Lịch chỉ đổi chế độ Windows vì hồ sơ không khả dụng.');
    case 'error': return t('Không áp dụng được quy tắc tự động.');
    default: return t('Chưa có thay đổi tự động trong phiên này.');
  }
}

function App() {
  const { mode, accent, syncAccentFromSystem, syncModeFromSystem } = useTheme();
  const refreshWeather = useWeatherStore((state) => state.refreshWeather);
  const fetchWeatherConfig = useWeatherThemeStore((state) => state.fetchConfig);
  const fetchLicense = useLicenseStore((state) => state.fetchLicense);
  const tier = useLicenseStore((state) => state.tier);
  const expiresAt = useLicenseStore((state) => state.expiresAt);
  const [appearanceOverride, setAppearanceOverride] = useState<'light' | 'dark'>();
  const appearance = appearanceOverride ?? mode.toLowerCase();
  const [active, setActive] = useState<NavId>('overview');
  const [showOnboarding, setShowOnboarding] = useState(shouldShowOnboarding);
  const [automation, setAutomation] = useState<AutomationStatus>();
  const [weatherActivity, setWeatherActivity] = useState(false);

  useEffect(() => {
    void syncAccentFromSystem();
    void syncModeFromSystem();
    void fetchLicense();
    void fetchWeatherConfig();

    if (isTauri) {
      // WebView chưa nhớ ngôn ngữ (VD: dữ liệu WebView bị xóa) nhưng backend đã có → theo backend.
      void useAppSettingsStore
        .getState()
        .load()
        .then(() => {
          const saved = useAppSettingsStore.getState().settings?.language;
          if (saved && saved !== 'system' && !hasStoredLanguagePreference()) {
            storeLanguagePreference(saved);
            window.location.reload();
          }
        })
        .catch(() => undefined);
      void useLicenseStore.getState().fetchProOffer();
      void appInit()
        .then((res) => {
          setLibraryBaseDir(res.library_dir);
        })
        .catch((err) => console.warn('app_init failed:', err));
    }
  }, [syncAccentFromSystem, syncModeFromSystem, fetchLicense, fetchWeatherConfig]);

  // Đăng ký toàn bộ sự kiện Tauri nền ở cấp App (hoạt động trên mọi tab, an toàn với StrictMode)
  useEffect(() => {
    if (!isTauri) return;
    let cancelled = false;
    const unlisteners: Array<() => void> = [];

    unlisteners.push(useSmartContextStore.getState().initListeners());
    void listen<AutomationStatus>('auradesk://automation-changed', ({ payload }) => {
      setAutomation(payload);
      setWeatherActivity(false);
      if (!payload.schedule_waiting && ['app', 'schedule', 'schedule_fallback', 'restored'].includes(payload.source)) {
        void syncAfterSystemApply({ skipAutoHooks: true });
      }
    }).then((fn) => {
      if (cancelled) fn();
      else unlisteners.push(fn);
    });

    // 2. Sự kiện thời tiết cập nhật từ nền (`weather-updated`)
    void listen<WeatherResponse>('weather-updated', (event) => {
      useWeatherStore.getState().applyWeatherPayload(event.payload);
    }).then((fn) => {
      if (cancelled) fn();
      else unlisteners.push(fn);
    });

    // 3. Sự kiện tự động áp dụng theme thời tiết từ nền (`weather-theme-applied`)
    void listen<{ state: string; applied_items: string[] }>('weather-theme-applied', (event) => {
      setWeatherActivity(true);
      void useWeatherThemeStore.getState().fetchConfig();
      void useWeatherThemeStore.getState().fetchProfiles();
      void syncAfterSystemApply({
        wallpaperChanged: event.payload.applied_items?.includes('wallpaper') ?? false,
      });
    }).then((fn) => {
      if (cancelled) fn();
      else unlisteners.push(fn);
    });

    return () => {
      cancelled = true;
      while (unlisteners.length > 0) {
        unlisteners.pop()?.();
      }
    };
  }, []);

  useEffect(() => {
    if (tier !== 'Trial' || !expiresAt) return;
    const remaining = Number(expiresAt) * 1000 - Date.now();
    // Giới hạn độ trễ <= 2^31 - 1 ms (~24.8 ngày) tránh tràn 32-bit của setTimeout
    const delay = Math.min(Math.max(1000, remaining), 2_147_483_647);
    const timer = window.setTimeout(() => void fetchLicense(), delay);
    return () => window.clearTimeout(timer);
  }, [tier, expiresAt, fetchLicense]);

  useEffect(() => {
    void refreshWeather();
    const timer = window.setInterval(() => void refreshWeather(), 15 * 60 * 1000);
    return () => window.clearInterval(timer);
  }, [refreshWeather]);

  useEffect(() => {
    if (!isTauri || active !== 'automation') return;
    let cancelled = false;
    const refresh = () => {
      void automationStatus().then((status) => {
        if (!cancelled) setAutomation(status);
      }).catch(console.warn);
    };
    refresh();
    const timer = window.setInterval(refresh, 2000);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, [active]);

  const accentStyle = {
    '--accent': `rgb(${accent.r} ${accent.g} ${accent.b})`,
    '--accent-rgb': `${accent.r} ${accent.g} ${accent.b}`,
  } as CSSProperties;

  const handleNavigate = (id: NavId) => {
    if (id === active) return;
    setActive(id);
    window.scrollTo({ top: 0, behavior: 'instant' });
    document.getElementById('workspace')?.focus({ preventScroll: true });
  };

  const handleOnboardingFinish = (goToLibrary: boolean) => {
    setShowOnboarding(false);
    if (goToLibrary) handleNavigate('library');
  };

  const currentLabel = NAV_ITEMS.find((item) => item.id === active)?.label ?? t('Tổng quan');

  return (
    <div className="aura-shell" data-theme={appearance} style={accentStyle}>
      <Sidebar active={active} onNavigate={handleNavigate} appearance={appearance} onAppearanceChange={setAppearanceOverride} />
      <div className="aura-workspace">
        <TopBar activeTab={active} onNavigate={handleNavigate} />
        <main id="workspace" tabIndex={-1} aria-label={currentLabel} className="aura-content">
          {active === 'overview' && <Hero onNavigate={handleNavigate} />}
          {active !== 'overview' && <h1 className="aura-page-title">{currentLabel}</h1>}

          {active === 'appearance' && (
            <div className="aura-pane">
              <LiveDesktopPreview />
              <div className="aura-split">
                <WallpaperPreview />
                <ThemePicker />
              </div>
              <AccentColorPicker />
              <ChameleonCard />
              <div className="aura-split">
                <SoundSchemeCard />
                <LockScreenSyncCard />
              </div>
            </div>
          )}

          <Suspense fallback={<div className="aura-glass-subcard rounded-2xl p-6 text-xs text-white/50">{t('Đang tải…')}</div>}>
            {active === 'atmosphere' && (
              <div className="aura-pane">
                <WeatherCard />
                <DynamicWeatherSection />
              </div>
            )}

            {active === 'automation' && (
              <div className="aura-pane">
                <section className="aura-widget-panel">
                  <h2>{t('Tự động hóa gần nhất')}</h2>
                  <p role="status">{weatherActivity
                    ? t('Thời tiết đã kích hoạt đổi giao diện.')
                    : automationMessage(automation ?? { source: '', label: null, schedule_waiting: false, error: null })}</p>
                  {automation?.schedule_waiting && <p>{t('Lịch đang chờ bạn rời ứng dụng hiện tại.')}</p>}
                  {automation?.error && <p>{translateBackendMessage(automation.error)}</p>}
                  <p>{t('Khi trùng lịch, quy tắc ứng dụng được ưu tiên. Chỉnh tay sẽ hủy lượt tự động đang chờ.')}</p>
                </section>
                <ThemeScheduleCard />
                <SmartContextSection />
                <DynamicWeatherSection />
              </div>
            )}

            {active === 'widgets' && <DesktopWidgetsSection />}

            {active === 'library' && (
              <div className="aura-pane">
                <OfflineGallery />
                <UserPresetsSection />
                <AuraStudioSection />
                <details className="aura-glass aura-disclosure">
                  <summary>{t('Bộ nhớ đệm đám mây')}</summary>
                  <CloudCacheManager />
                </details>
              </div>
            )}
          </Suspense>

          {active === 'license' && (
            <div className="aura-pane">
              <PanicRevertButton />
              <div className="aura-split">
                <SettingsGeneral />
                <LicenseStatus />
              </div>
              <SettingsPrivacy />
              <div className="aura-split">
                <SettingsData />
                <SettingsAbout onReplayOnboarding={() => setShowOnboarding(true)} />
              </div>
            </div>
          )}
        </main>
      </div>
      {showOnboarding && <OnboardingDialog onFinish={handleOnboardingFinish} />}
      <Toaster />
    </div>
  );
}

export default App;
