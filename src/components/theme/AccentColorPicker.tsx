import { useState, useEffect } from 'react';
import { Card } from '@/components/common/Card';
import { IconPalette, IconCheck } from '@/components/common/Icons';
import { useTheme } from '@/hooks/useTheme';
import { playClickSound, playSuccessSound } from '@/lib/sound';
import { t } from '@/i18n';

interface ColorPreset {
  label: string;
  sublabel: string;
  hex: string;
  r: number;
  g: number;
  b: number;
}

const EYE_CARE_PRESETS: ColorPreset[] = [
  { label: 'Midnight Slate', sublabel: t('Xám chàm dịu đêm'), hex: '#4E5D78', r: 78, g: 93, b: 120 },
  { label: 'Nordic Steel', sublabel: t('Xanh thép Bắc Âu'), hex: '#5B7B9A', r: 91, g: 123, b: 154 },
  { label: 'Misty Sage', sublabel: t('Rêu khói êm thị giác'), hex: '#527873', r: 82, g: 120, b: 115 },
  { label: 'Warm Latte', sublabel: t('Nâu be cà phê ấm'), hex: '#A88865', r: 168, g: 136, b: 101 },
  { label: 'Dusty Clay', sublabel: t('Cam đất gốm mờ'), hex: '#A06A5E', r: 160, g: 106, b: 94 },
  { label: 'Soft Charcoal', sublabel: t('Than chì tối giản'), hex: '#64748B', r: 100, g: 116, b: 139 },
];

const VIBRANT_PRESETS: ColorPreset[] = [
  { label: 'Windows Blue', sublabel: t('Xanh Windows gốc'), hex: '#0078D7', r: 0, g: 120, b: 215 },
  { label: 'Electric Violet', sublabel: t('Tím rực rỡ'), hex: '#8B5CF6', r: 139, g: 92, b: 246 },
  { label: 'Emerald Green', sublabel: t('Ngọc lục bảo tươi'), hex: '#10B981', r: 16, g: 185, b: 129 },
  { label: 'Amber Flame', sublabel: t('Hổ phách ấm sáng'), hex: '#F59E0B', r: 245, g: 158, b: 11 },
  { label: 'Rose Velvet', sublabel: t('Hồng sen quyến rũ'), hex: '#F43F5E', r: 244, g: 63, b: 94 },
  { label: 'Silver Slate', sublabel: t('Bạc xám thanh lịch'), hex: '#94A3B8', r: 148, g: 163, b: 184 },
];

function toHex(value: number) {
  return value.toString(16).padStart(2, '0');
}

function hexToRgb(hexStr: string) {
  const value = hexStr.replace('#', '').trim();
  if (!/^[0-9a-fA-F]{6}$/.test(value)) {
    return null;
  }
  return {
    r: parseInt(value.slice(0, 2), 16),
    g: parseInt(value.slice(2, 4), 16),
    b: parseInt(value.slice(4, 6), 16),
  };
}

export function AccentColorPicker() {
  const { accent, setAccent, isLoading, error } = useTheme();
  const [activeTab, setActiveTab] = useState<'eyecare' | 'vibrant'>('eyecare');
  const [customHex, setCustomHex] = useState('');
  const [debounceTimer, setDebounceTimer] = useState<ReturnType<typeof setTimeout> | null>(null);

  const currentHex = `#${toHex(accent.r)}${toHex(accent.g)}${toHex(accent.b)}`.toUpperCase();
  const colorized = accent.prevalence === 1;

  useEffect(() => {
    return () => {
      if (debounceTimer) clearTimeout(debounceTimer);
    };
  }, [debounceTimer]);

  const applyColor = (rgb: { r: number; g: number; b: number }, prevalence = accent.prevalence) => {
    playClickSound();
    void setAccent({ ...rgb, a: 255, color_prevalence: prevalence });
    playSuccessSound();
  };

  const handleColorPickerChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const hex = e.target.value.toUpperCase();
    setCustomHex(hex);
    const rgb = hexToRgb(hex);
    if (!rgb) return;

    if (debounceTimer) clearTimeout(debounceTimer);
    const timer = setTimeout(() => {
      applyColor(rgb);
    }, 100);
    setDebounceTimer(timer);
  };

  const handleCustomApply = () => {
    const rgb = hexToRgb(customHex);
    if (rgb) {
      applyColor(rgb);
    }
  };

  return (
    <Card
      title={t('Màu nhấn (Accent Color)')}
      subtitle={t('Đồng bộ điểm nhấn thanh trượt, toggle, icon và viền cửa sổ')}
      icon={<IconPalette width={16} height={16} />}
      className="h-full flex flex-col justify-between"
    >
      <div>
        {/* Banner hiển thị màu hiện tại & Ô Tự chọn màu tùy chỉnh */}
        <div className="aura-glass-subcard flex flex-col sm:flex-row sm:items-center justify-between gap-4 rounded-2xl p-3.5">
          <div className="flex items-center gap-3">
            <div className="relative">
              <span
                className="block h-12 w-12 rounded-2xl ring-2 ring-white/20 shadow-md transition-all duration-300"
                style={{ backgroundColor: `rgb(${accent.r} ${accent.g} ${accent.b})` }}
              />
              <span
                className="absolute inset-0 rounded-2xl opacity-40 blur-md pointer-events-none"
                style={{ backgroundColor: `rgb(${accent.r} ${accent.g} ${accent.b})` }}
              />
            </div>
            <div>
              <div className="text-[10px] font-bold uppercase tracking-wider text-white/40">
                {t('Màu đang áp dụng')}
              </div>
              <div className="font-mono text-base font-bold text-white tracking-wide">
                {currentHex}
              </div>
              <div className="text-[10px] text-white/35">
                rgb({accent.r}, {accent.g}, {accent.b})
              </div>
            </div>
          </div>

          {/* Ô Tự chọn màu tùy chỉnh (Custom Color Picker) */}
          <div className="flex items-center gap-2 border-t border-white/[0.06] pt-3 sm:border-t-0 sm:pt-0">
            <label
              className="group flex h-9 items-center gap-2 cursor-pointer rounded-xl border border-white/10 bg-white/[0.05] px-3 text-xs font-semibold text-white/80 transition-all hover:border-white/25 hover:bg-white/[0.1] hover:text-white"
              title={t('Mở bảng màu RGB tùy chọn')}
            >
              <input
                type="color"
                value={currentHex}
                disabled={isLoading}
                onChange={handleColorPickerChange}
                className="h-0 w-0 opacity-0 absolute"
              />
              <span
                className="h-4 w-4 rounded-full ring-1 ring-white/40 shadow-sm"
                style={{ backgroundColor: `rgb(${accent.r} ${accent.g} ${accent.b})` }}
              />
              <span>{t('Tự chọn màu')}</span>
            </label>

            {/* Input dán mã Hex */}
            <div className="flex items-center rounded-xl border border-white/10 bg-black/50 px-2 h-9">
              <span className="text-white/30 text-xs font-mono">#</span>
              <input
                type="text"
                placeholder="FFFFFF"
                value={customHex.replace('#', '')}
                onChange={(e) => setCustomHex(`#${e.target.value.trim().toUpperCase()}`)}
                maxLength={6}
                className="w-16 bg-transparent text-xs font-mono uppercase text-white outline-none pl-1"
              />
              <button
                type="button"
                onClick={handleCustomApply}
                disabled={!hexToRgb(customHex) || isLoading}
                className="rounded-lg bg-white/10 px-2 py-0.5 text-[10px] font-bold text-white hover:bg-white/20 disabled:opacity-30 transition-colors"
              >
                {t('Áp dụng')}
              </button>
            </div>
          </div>
        </div>

        {/* Tab Switcher: Eye-Care vs Vibrant */}
        <div className="mt-4 flex items-center gap-2 rounded-xl border border-white/[0.08] bg-black/30 p-1">
          <button
            type="button"
            onClick={() => {
              playClickSound();
              setActiveTab('eyecare');
            }}
            className={`flex-1 flex items-center justify-center gap-1.5 rounded-lg py-1.5 text-xs font-bold transition-all ${
              activeTab === 'eyecare'
                ? 'bg-emerald-500/20 text-emerald-300 shadow border border-emerald-500/30'
                : 'text-white/50 hover:text-white/80'
            }`}
          >
            <span>🌿</span>
            <span>{t('Dịu mắt (Eye-Care - Khuyên dùng)')}</span>
          </button>
          <button
            type="button"
            onClick={() => {
              playClickSound();
              setActiveTab('vibrant');
            }}
            className={`flex-1 flex items-center justify-center gap-1.5 rounded-lg py-1.5 text-xs font-bold transition-all ${
              activeTab === 'vibrant'
                ? 'bg-white/[0.1] text-white shadow border border-white/15'
                : 'text-white/50 hover:text-white/80'
            }`}
          >
            <span>✨</span>
            <span>{t('Năng động (Vibrant)')}</span>
          </button>
        </div>

        {/* Lưới các ô màu Swatches (Kích thước lớn, không bị cắt chữ) */}
        <div className="mt-4 grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-3 gap-2.5">
          {(activeTab === 'eyecare' ? EYE_CARE_PRESETS : VIBRANT_PRESETS).map((preset) => {
            const isSelected =
              preset.r === accent.r && preset.g === accent.g && preset.b === accent.b;

            return (
              <button
                key={preset.label}
                type="button"
                onClick={() => applyColor(preset, activeTab === 'eyecare' ? 0 : accent.prevalence)}
                disabled={isLoading}
                className={`group relative flex items-center gap-3 rounded-2xl border p-2.5 text-left transition-all duration-200 disabled:opacity-50 ${
                  isSelected
                    ? 'border-emerald-400/80 bg-emerald-500/[0.12] ring-2 ring-emerald-400/40 shadow-lg'
                    : 'border-white/[0.08] bg-white/[0.02] hover:border-white/25 hover:bg-white/[0.05]'
                }`}
              >
                {/* Swatch tròn lớn */}
                <div className="relative shrink-0">
                  <span
                    className="block h-8 w-8 rounded-full shadow-inner ring-2 ring-white/20 transition-transform group-hover:scale-105"
                    style={{ backgroundColor: preset.hex }}
                  />
                  {isSelected && (
                    <span className="absolute inset-0 flex items-center justify-center rounded-full bg-black/30 text-white text-xs font-bold">
                      ✓
                    </span>
                  )}
                </div>

                {/* Thông tin màu: Đầy đủ tên & mã hex không bị cắt */}
                <div className="min-w-0 flex-1">
                  <div className="flex items-center justify-between gap-1">
                    <span className="font-bold text-xs text-white tracking-tight">
                      {preset.label}
                    </span>
                    <span className="font-mono text-[10px] text-white/50">
                      {preset.hex}
                    </span>
                  </div>
                  <div className="text-[10px] text-white/40 leading-tight mt-0.5">
                    {preset.sublabel}
                  </div>
                </div>
              </button>
            );
          })}
        </div>
      </div>

      {/* Taskbar Color Prevalence Toggle */}
      <div className="mt-5 border-t border-white/[0.08] pt-3.5 space-y-2.5">
        <div className="flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-xs font-semibold text-white/90">
              {t('Tô màu tràn Taskbar & Tiêu đề cửa sổ')}
            </div>
            <div className="text-[11px] text-white/40">
              {colorized
                ? t('Đang bật: Toàn bộ thanh Taskbar bị phủ màu đậm (có thể gây chói mắt)')
                : t('Đang tắt: Taskbar màu tối Acrylic tự nhiên của Windows 11, cực kỳ êm mắt')}
            </div>
          </div>

          <button
            type="button"
            role="switch"
            aria-checked={colorized}
            onClick={() => applyColor({ r: accent.r, g: accent.g, b: accent.b }, colorized ? 0 : 1)}
            disabled={isLoading}
            className={`relative h-6 w-11 shrink-0 rounded-full transition-colors duration-200 disabled:opacity-50 ${
              colorized ? 'bg-amber-500' : 'bg-white/15'
            }`}
          >
            <span
              className={`absolute top-0.5 h-5 w-5 rounded-full bg-white shadow transition-transform duration-200 ${
                colorized ? 'translate-x-[22px]' : 'translate-x-0.5'
              }`}
            />
          </button>
        </div>

        {/* Cảnh báo & nút tắt màu chói nếu đang bật */}
        {colorized ? (
          <div className="flex items-center justify-between gap-2 rounded-xl border border-amber-500/30 bg-amber-500/10 px-3 py-2 text-[11px] text-amber-200">
            <span>{t('⚠️ Thanh Taskbar đang bị tràn màu đậm.')}</span>
            <button
              type="button"
              onClick={() => applyColor({ r: accent.r, g: accent.g, b: accent.b }, 0)}
              disabled={isLoading}
              className="shrink-0 rounded-lg bg-amber-400 px-2.5 py-1 text-[10px] font-bold text-black hover:bg-amber-300 transition-colors shadow-sm"
            >
              {t('Tắt ngay (Bảo vệ mắt)')}
            </button>
          </div>
        ) : (
          <div className="flex items-center gap-2 text-[11px] text-emerald-400/90 bg-emerald-500/[0.05] border border-emerald-500/20 rounded-xl px-3 py-1.5">
            <IconCheck width={13} height={13} className="shrink-0" />
            <span>{t('Chế độ dịu mắt đang kích hoạt: Taskbar đen mờ sang trọng, không chói lóa.')}</span>
          </div>
        )}

        {error && (
          <div className="rounded-xl border border-rose-500/20 bg-rose-500/10 p-2 text-[10px] text-rose-300">
            {t('Lỗi áp dụng màu nhấn:')} {error}
          </div>
        )}
      </div>
    </Card>
  );
}
