import { invoke } from '@/lib/invoke';
import { isTauri } from '@/lib/env';
import type { CatalogManifest, CollectionItem } from '@/types/catalog';

export type ThemeMode = 'Light' | 'Dark';

export interface AccentColorRequest {
  r: number;
  g: number;
  b: number;
  a: number;
  color_prevalence: number;
  [key: string]: unknown;
}

export interface AppInitResponse {
  backup_exists: boolean;
  version: string;
  baseline_version: number;
  baseline_created_at: string;
  baseline_legacy: boolean;
  snapshot_version: number;
  library_dir?: string;
}

export interface RestoreReport {
  success: boolean;
  restored_items: string[];
  failed_items: string[];
}

export interface WallpaperResponse {
  path: string;
}

export interface CursorPackRequest {
  name: string;
  paths: Array<[string, string]>;
  [key: string]: unknown;
}

export interface FolderIconRequest {
  folder_path: string;
  icon_path: string;
  icon_index: number;
  [key: string]: unknown;
}

// App commands
export async function appInit(): Promise<AppInitResponse> {
  return invoke('app_init');
}

export async function appPanicRevert(): Promise<RestoreReport> {
  return invoke('app_panic_revert');
}

export async function appUndoApply(): Promise<RestoreReport> {
  if (isTauri) {
    return invoke('app_undo_apply');
  }
  return { success: true, restored_items: ['preview'], failed_items: [] };
}

export async function appResetBaseline(confirmation = 'RESET_BASELINE'): Promise<AppInitResponse> {
  return invoke('app_reset_baseline', { confirmation });
}

export async function appHasUndo(): Promise<boolean> {
  if (isTauri) {
    return invoke('app_has_undo');
  }
  return false;
}

// Theme commands
export async function themeGetMode(): Promise<ThemeMode> {
  if (isTauri) {
    return invoke('theme_get_mode');
  }
  return 'Dark';
}

export async function themeSet(mode: ThemeMode): Promise<boolean> {
  return invoke('theme_set', { mode });
}

export interface AccentColorResponse {
  r: number;
  g: number;
  b: number;
  a: number;
  color_prevalence: number;
}

export async function themeGetAccent(): Promise<AccentColorResponse> {
  return invoke('theme_get_accent');
}

export async function themeSetAccent(req: AccentColorRequest): Promise<boolean> {
  // Tauri command nhận tham số tên `req`, không phải các field rải phẳng.
  return invoke('theme_set_accent', { req });
}

// Wallpaper commands
export async function themeSetWallpaper(path: string): Promise<boolean> {
  return invoke('theme_set_wallpaper', { path });
}

export async function wallpaperGetCurrent(): Promise<WallpaperResponse> {
  return invoke('wallpaper_get_current');
}

export async function appPickImageFile(): Promise<string | null> {
  if (isTauri) {
    return invoke('app_pick_image_file');
  }
  return null;
}

export async function wallpaperPickFile(): Promise<string | null> {
  if (isTauri) {
    return invoke('wallpaper_pick_file');
  }
  return null;
}

export async function wallpaperSetFromUrl(url: string): Promise<string> {
  if (isTauri) {
    return invoke('wallpaper_set_from_url', { url });
  }
  return url;
}

// Weather commands
export interface WeatherResponse {
  temperature_c: number;
  state: string;
  is_day: boolean;
  last_updated: string;
  /** Dòng ghi nguồn bắt buộc (CC BY 4.0) của nhà cung cấp đang dùng. */
  attribution?: string;
}

export interface WeatherThemeConfig {
  auto_apply: boolean;
  check_interval_mins: number;
  city_name: string;
  locality_name?: string | null;
  latitude: number;
  longitude: number;
  timezone: string;
  apply_theme: boolean;
  apply_accent: boolean;
  apply_wallpaper: boolean;
  apply_cursor: boolean;
  last_applied_state?: string | null;
}

export interface WeatherProfileDto {
  state: string;
  label: string;
  time_range: string;
  description: string;
  mode: string;
  accent: string;
  wallpaper_preview: string;
  wallpaper_file: string;
  cursor: string;
  is_current: boolean;
  is_applied: boolean;
}

export interface ApplyWeatherResponse {
  success: boolean;
  state: string;
  applied_items: string[];
}

/** `force = true` bỏ qua cache backend (chỉ dùng khi người dùng chủ động làm mới). */
export async function weatherGetCurrent(force = false): Promise<WeatherResponse> {
  return invoke('weather_get_current', { force });
}

export async function weatherGetConfig(): Promise<WeatherThemeConfig> {
  return invoke('weather_get_config');
}

export async function weatherSaveConfig(config: WeatherThemeConfig): Promise<void> {
  return invoke('weather_save_config', { config });
}

export async function weatherGetProfiles(): Promise<WeatherProfileDto[]> {
  return invoke('weather_get_profiles');
}

export async function weatherApplyProfile(stateId: string): Promise<ApplyWeatherResponse> {
  return invoke('weather_apply_profile', { stateId });
}

export async function weatherSyncNow(): Promise<ApplyWeatherResponse> {
  return invoke('weather_sync_now');
}

// Cursor commands
export async function cursorInstall(req: CursorPackRequest): Promise<boolean> {
  return invoke('cursor_install', { req });
}

export async function cursorGetKeys(): Promise<string[]> {
  return invoke('cursor_get_keys');
}

// Folder icon commands
export async function folderIconApply(req: FolderIconRequest): Promise<boolean> {
  return invoke('folder_icon_apply', { req });
}

export async function folderIconRemove(folderPath: string): Promise<boolean> {
  // Tauri đổi tên tham số Rust `folder_path` thành `folderPath` ở phía JS.
  return invoke('folder_icon_remove', { folderPath });
}

// Cloud commands
export interface DownloadRequest {
  object_key: string;
  expected_sha256?: string;
  [key: string]: unknown;
}

export interface CacheEntry {
  object_key: string;
  local_path: string;
  size: number;
  sha256: string;
  cached_at: string;
}

export interface CacheStatusResponse {
  total_size_mb: number;
  entry_count: number;
  max_cache_size_mb: number;
  entries: CacheEntry[];
}

export interface ThemeFile {
  kind: string;
  path: string;
  size: number;
  sha256: string;
  mime: string;
}

export interface ThemeEntry {
  id: string;
  name: string;
  author: string;
  version: string;
  type: string;
  preview_url: string;
  mode?: string;
  accent?: string;
  category?: string;
  category_title?: string;
  files: ThemeFile[];
  tier_required: string;
  price_cents: number;
  currency: string;
  is_downloaded: boolean;
  is_locked?: boolean;
}

export interface CloudStatusResponse {
  configured: boolean;
  endpoint: string;
  bucket: string;
  public_base_url: string | null;
  config_path: string;
  cache_dir: string;
  max_cache_size_mb: number;
  message: string;
}

export async function cloudDownload(req: DownloadRequest): Promise<string> {
  return invoke('cloud_download', { req });
}

export async function cloudDownloadTheme(themeId: string): Promise<string[]> {
  return invoke('cloud_download_theme', { themeId });
}

export async function cloudCacheStatus(): Promise<CacheStatusResponse> {
  return invoke('cloud_cache_status');
}

export async function cloudGetStatus(): Promise<CloudStatusResponse> {
  return invoke('cloud_get_status');
}

export async function cloudListThemes(): Promise<ThemeEntry[]> {
  if (!isTauri) {
    try {
      const res = await fetch('/library/theme_manifest.json');
      if (res.ok) {
        const data = await res.json();
        return data.themes || [];
      }
    } catch {
      // fallback
    }
    return [];
  }
  try {
    const list = await invoke<ThemeEntry[]>('cloud_list_themes');
    if (list && list.length > 0) return list;
  } catch (err) {
    console.warn('cloud_list_themes failed, using manifest fallback', err);
  }
  try {
    const res = await fetch('/library/theme_manifest.json');
    if (res.ok) {
      const data = await res.json();
      return data.themes || [];
    }
  } catch {
    // fallback
  }
  return [];
}

export async function cloudFetchManifest(): Promise<unknown> {
  return invoke('cloud_fetch_manifest');
}

export async function cloudClearCache(): Promise<CacheStatusResponse> {
  return invoke('cloud_clear_cache');
}

export async function cloudDeleteCacheEntry(objectKey: string): Promise<CacheStatusResponse> {
  return invoke('cloud_delete_cache_entry', { objectKey });
}

export async function cloudApplyThemeFromCache(themeId: string): Promise<string[]> {
  return invoke('cloud_apply_theme_from_cache', { themeId });
}

export async function cloudOpenCacheDir(): Promise<void> {
  return invoke('cloud_open_cache_dir');
}

export async function cloudExportUploadPackage(): Promise<string> {
  return invoke('cloud_export_upload_package');
}

// Store license commands
export interface StorePurchaseRequest {
  product_id: string;
  [key: string]: unknown;
}

export interface StoreOffer {
  store_id: string;
  product_id: string;
  title: string;
  formatted_price: string;
}

export interface StoreLicenseResponse {
  tier: 'Free' | 'Trial' | 'Subscription' | 'ProLifetime';
  is_active: boolean;
  expires_at: string | null;
  add_ons: Array<{
    product_id: string;
    is_active: boolean;
    expires_at: string | null;
  }>;
}

export interface StorePurchaseResponse {
  status: string;
  product_id: string;
}

export async function storeGetLicense(): Promise<StoreLicenseResponse> {
  return invoke('store_get_license');
}

export async function storePurchase(req: StorePurchaseRequest): Promise<StorePurchaseResponse> {
  return invoke('store_purchase', { req });
}

export async function storeGetProOffer(): Promise<StoreOffer | null> {
  return invoke('store_get_pro_offer');
}

export async function storeCheckLicense(): Promise<StoreLicenseResponse> {
  return invoke('store_check_license');
}

export async function storeGetAddOnLicenses(): Promise<Array<{
  product_id: string;
  is_active: boolean;
  expires_at: string | null;
}>> {
  return invoke('store_get_add_on_licenses');
}

// Catalog commands (Offline library)
export async function catalogLoad(): Promise<CatalogManifest> {
  if (isTauri) {
    return invoke('catalog_load');
  }
  const res = await fetch('/library/catalog.json');
  return res.json();
}

export async function catalogGetCollection(id: string): Promise<CollectionItem | null> {
  if (isTauri) {
    return invoke('catalog_get_collection', { id });
  }
  const manifest = await catalogLoad();
  return manifest.collections.find((c) => c.id === id) ?? null;
}

export interface ApplyCollectionRequest {
  collection_id: string;
  apply_theme: boolean;
  apply_accent: boolean;
  apply_wallpaper: boolean;
  apply_cursor: boolean;
  target_folder_path?: string | null;
  [key: string]: unknown;
}

export interface ApplyCollectionResponse {
  success: boolean;
  applied_items: string[];
}

export async function catalogApplyCollection(req: ApplyCollectionRequest): Promise<ApplyCollectionResponse> {
  if (isTauri) {
    return invoke('catalog_apply_collection', { req });
  }
  return { success: true, applied_items: ['preview_only'] };
}

export interface ApplySingleAssetRequest {
  asset_type: 'theme' | 'color' | 'wallpaper' | 'cursor' | 'icon';
  value: string;
  target_folder_path?: string | null;
  [key: string]: unknown;
}

export async function catalogApplySingleAsset(req: ApplySingleAssetRequest): Promise<boolean> {
  if (isTauri) {
    return invoke('catalog_apply_single_asset', { req });
  }
  return true;
}

export interface UserPreset {
  id: string;
  name: string;
  created_at: string;
  theme_mode: string;
  accent_hex: string;
  wallpaper_path: string;
  desktop?: {
    widgets: {
      bento: {
        is_enabled: boolean;
        flipclock_enabled: boolean;
        weather_enabled: boolean;
        quick_note_enabled: boolean;
        pomodoro_enabled: boolean;
      };
      omni: { active: string[] };
    };
  };
}

export async function presetList(): Promise<UserPreset[]> {
  if (isTauri) {
    return invoke('preset_list');
  }
  return [];
}

export async function presetSaveCurrent(name: string, includeWidgets = false): Promise<UserPreset> {
  if (isTauri) {
    return invoke('preset_save_current', { name, includeWidgets });
  }
  return {
    id: `preset_${Date.now()}`,
    name,
    created_at: String(Date.now()),
    theme_mode: 'Dark',
    accent_hex: '#0078D7',
    wallpaper_path: '',
  };
}

export async function presetApply(id: string): Promise<boolean> {
  if (isTauri) {
    return invoke('preset_apply', { id });
  }
  return true;
}

export async function presetDelete(id: string): Promise<boolean> {
  if (isTauri) {
    return invoke('preset_delete', { id });
  }
  return true;
}

// Media SMTC commands
export interface MediaStateResponse {
  is_playing: boolean;
  title: string;
  artist: string;
  album: string;
  has_session: boolean;
}

export async function mediaGetState(): Promise<MediaStateResponse> {
  if (isTauri) {
    return invoke('media_get_state');
  }
  return {
    is_playing: false,
    title: '',
    artist: '',
    album: '',
    has_session: false,
  };
}

export async function mediaControl(action: string): Promise<boolean> {
  if (isTauri) {
    return invoke('media_control', { action });
  }
  return true;
}

// Floating Desktop Dynamic Island commands
export async function islandToggleFloating(enable: boolean): Promise<boolean> {
  if (isTauri) {
    return invoke('island_toggle_floating', { enable });
  }
  return enable;
}

export async function islandResizeFloating(expanded: boolean): Promise<boolean> {
  if (isTauri) {
    return invoke('island_resize_floating', { expanded });
  }
  return true;
}

export async function islandIsFloatingActive(): Promise<boolean> {
  if (isTauri) {
    return invoke('island_is_floating_active');
  }
  return false;
}

export async function islandOpenMainApp(): Promise<boolean> {
  if (isTauri) {
    return invoke('island_open_main_app');
  }
  return true;
}

// Settings commands
export type ScheduleMode = 'off' | 'sun' | 'custom';

export interface ThemeSchedule {
  mode: ScheduleMode;
  /** "HH:MM" giờ địa phương. */
  light_at: string;
  dark_at: string;
  light_collection: string | null;
  dark_collection: string | null;
  light_profile?: string | null;
  dark_profile?: string | null;
  pause_until_next: boolean;
}

export interface AutomationStatus {
  source: '' | 'app' | 'schedule' | 'manual' | 'restored' | 'schedule_fallback' | 'error';
  label: string | null;
  schedule_waiting: boolean;
  error: string | null;
}

export function automationStatus(): Promise<AutomationStatus> {
  return invoke('automation_status');
}

export interface AppSettings {
  close_to_tray: boolean;
  theme_schedule: ThemeSchedule;
  /** Ngôn ngữ cho menu khay & hộp thoại native; giao diện web đọc từ localStorage (xem src/i18n). */
  language: 'system' | 'vi' | 'en';
}

export interface ScheduleStatus {
  desired: 'Light' | 'Dark' | null;
  next_change_at: number | null;
  next_mode: 'Light' | 'Dark' | null;
  sunrise: number | null;
  sunset: number | null;
}

export interface CitySuggestion {
  name: string;
  country_code: string;
  country: string;
  latitude: number;
  longitude: number;
  population: number;
}

export interface PlaceSuggestion {
  name: string;
  display_name: string;
  country_code: string;
  country: string;
  admin_area?: string | null;
  place_type: 'ward' | 'commune' | 'district' | 'city' | 'locality' | string;
  latitude: number;
  longitude: number;
  source: 'online' | 'offline' | string;
}

export interface HourlyPoint {
  time: number;
  temperature_c: number;
  symbol_code: string;
  rainy: boolean;
  precipitation_mm?: number;
  wind_speed_ms?: number;
  humidity?: number;
}

export interface DailyPoint {
  date: string;
  temp_min: number;
  temp_max: number;
  symbol_code: string;
  rainy: boolean;
  precipitation_mm: number;
}

export interface WeatherDetails {
  feels_like_c: number;
  humidity: number;
  wind_speed_ms: number;
  wind_direction_deg: number;
  pressure_hpa: number;
  cloud_percent: number;
  uv_index: number;
  dew_point_c: number;
  precipitation_mm: number;
}

export interface AirQualityInfo {
  us_aqi?: number | null;
  pm2_5?: number | null;
}

export interface WeatherForecast {
  city_name: string;
  locality_name?: string | null;
  hourly: HourlyPoint[];
  daily: DailyPoint[];
  details?: WeatherDetails | null;
  aqi?: AirQualityInfo | null;
  sunrise: number | null;
  sunset: number | null;
  polar: 'day' | 'night' | null;
}

export async function themeScheduleStatus(): Promise<ScheduleStatus> {
  return invoke('theme_schedule_status');
}

/** Tìm thành phố offline (GeoNames đóng gói sẵn, không gọi mạng). */
export async function weatherSearchCities(query: string): Promise<CitySuggestion[]> {
  return invoke('weather_search_cities', { query });
}

/** Tìm địa điểm chi tiết tới Phường/Xã (VN) và địa phương nhỏ (quốc tế) qua Photon/Nominatim + fallback offline. */
export async function weatherSearchPlaces(query: string, lang?: string): Promise<PlaceSuggestion[]> {
  return invoke('weather_search_places', { query, lang });
}

/** Định vị vị trí hiện tại (Windows Geolocation / IP) và reverse-geocode tới Phường/Xã. */
export async function weatherDetectCurrentLocation(): Promise<PlaceSuggestion> {
  return invoke('weather_detect_current_location');
}

/** Dự báo theo giờ/ngày từ cache + giờ mặt trời mọc/lặn tính cục bộ. */
export async function weatherGetForecast(): Promise<WeatherForecast> {
  return invoke('weather_get_forecast');
}

export interface StartupStatus {
  supported: boolean;
  enabled: boolean;
  locked_by_user: boolean;
  locked_by_policy: boolean;
}

export interface WipeReport {
  reverted: boolean;
  removed: string[];
  failed: string[];
}

export type SettingsFolder = 'data' | 'logs' | 'assets';
export type SettingsLink = 'store' | 'store_review' | 'startup_settings' | 'met_terms' | 'cc_by';

export async function settingsGet(): Promise<AppSettings> {
  return invoke('settings_get');
}

export async function settingsSave(settings: AppSettings): Promise<AppSettings> {
  return invoke('settings_save', { settings });
}

export async function startupGetStatus(): Promise<StartupStatus> {
  return invoke('startup_get_status');
}

export async function startupSetEnabled(enabled: boolean): Promise<StartupStatus> {
  return invoke('startup_set_enabled', { enabled });
}

export async function settingsOpenFolder(kind: SettingsFolder): Promise<void> {
  return invoke('settings_open_folder', { kind });
}

export async function settingsOpenLink(target: SettingsLink): Promise<void> {
  return invoke('settings_open_link', { target });
}

/** Khôi phục Windows về Baseline rồi xóa dữ liệu AuraDesk; ứng dụng tự thoát sau ~1.5 giây. */
export async function settingsWipeUserData(confirmation: string): Promise<WipeReport> {
  return invoke('settings_wipe_user_data', { confirmation });
}
