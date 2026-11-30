import { useEffect, useId, useRef, useState } from 'react';
import {
  weatherDetectCurrentLocation,
  weatherSearchPlaces,
  type PlaceSuggestion,
} from '@/lib/api';
import { isTauri } from '@/lib/env';
import { CITY_PRESETS, type CityPreset } from '@/stores/weatherThemeStore';
import { localeTag, t } from '@/i18n';

interface CitySearchProps {
  currentCity: string;
  currentLocality?: string | null;
  onSelect: (city: CityPreset) => void | Promise<void>;
}

const DEBOUNCE_MS = 220;

const PLACE_TYPE_LABEL: Record<string, string> = {
  ward: t('Phường/Xã'),
  commune: t('Xã/Thị trấn'),
  district: t('Quận/Huyện'),
  city: t('Thành phố'),
  locality: t('Địa phương'),
};

/** Combobox tìm địa điểm chính xác tới Phường/Xã (VN) và địa phương nhỏ (quốc tế) + Định vị GPS/IP. */
export function CitySearch({ currentCity, currentLocality, onSelect }: CitySearchProps) {
  const listId = useId();
  const [query, setQuery] = useState('');
  const [open, setOpen] = useState(false);
  const [results, setResults] = useState<PlaceSuggestion[]>([]);
  const [highlight, setHighlight] = useState(0);
  const [busy, setBusy] = useState(false);
  const [detecting, setDetecting] = useState(false);
  const [searchError, setSearchError] = useState<string | null>(null);
  const requestRef = useRef(0);

  const presets: PlaceSuggestion[] = CITY_PRESETS.map((p) => ({
    name: p.name,
    display_name: p.name,
    country_code: 'VN',
    country: t('Việt Nam'),
    admin_area: null,
    place_type: 'city',
    latitude: p.latitude,
    longitude: p.longitude,
    source: 'offline',
  }));
  const options = query.trim().length >= 2 ? results : presets;

  useEffect(() => {
    const q = query.trim();
    if (q.length < 2 || !isTauri) {
      setResults([]);
      return;
    }
    const requestId = ++requestRef.current;
    const timer = window.setTimeout(() => {
      void weatherSearchPlaces(q, localeTag)
        .then((found) => {
          if (requestId === requestRef.current) {
            setResults(found);
            setHighlight(0);
            setSearchError(null);
          }
        })
        .catch(() => requestId === requestRef.current && setResults([]));
    }, DEBOUNCE_MS);
    return () => window.clearTimeout(timer);
  }, [query]);

  const choose = async (place: PlaceSuggestion) => {
    setOpen(false);
    setQuery('');
    setSearchError(null);
    setBusy(true);
    try {
      const cityLabel = place.display_name || place.name;
      await onSelect({
        name: cityLabel,
        localityName: place.name,
        latitude: place.latitude,
        longitude: place.longitude,
        timezone: 'auto',
      });
    } finally {
      setBusy(false);
    }
  };

  const handleDetectLocation = async () => {
    if (!isTauri || detecting) return;
    setDetecting(true);
    setSearchError(null);
    try {
      const detected = await weatherDetectCurrentLocation();
      await choose(detected);
    } catch (err) {
      setSearchError(err instanceof Error ? err.message : String(err));
    } finally {
      setDetecting(false);
    }
  };

  const onKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setOpen(true);
      setHighlight((h) => Math.min(h + 1, options.length - 1));
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setHighlight((h) => Math.max(h - 1, 0));
    } else if (e.key === 'Enter' && open && options[highlight]) {
      e.preventDefault();
      void choose(options[highlight]);
    } else if (e.key === 'Escape' && open) {
      e.stopPropagation();
      setOpen(false);
    }
  };

  const placeholderLabel = currentLocality && currentLocality !== currentCity
    ? `${currentLocality} · ${currentCity}`
    : currentCity;

  return (
    <div className="relative">
      <div className="mt-1.5 flex items-center gap-2">
        <input
          type="text"
          role="combobox"
          aria-expanded={open}
          aria-controls={listId}
          aria-autocomplete="list"
          aria-activedescendant={open && options[highlight] ? `${listId}-${highlight}` : undefined}
          placeholder={
            busy
              ? t('Đang cập nhật…')
              : t('{0} — gõ Phường/Xã, Quận, hoặc địa phương…', placeholderLabel)
          }
          value={query}
          disabled={busy}
          onChange={(e) => {
            setQuery(e.target.value);
            setOpen(true);
          }}
          onFocus={() => setOpen(true)}
          onBlur={() => window.setTimeout(() => setOpen(false), 140)}
          onKeyDown={onKeyDown}
          className="w-full rounded-xl border border-white/15 bg-black/35 px-3.5 py-2 text-xs text-white placeholder-white/45 backdrop-blur-md transition focus:border-[var(--accent)] focus:outline-none"
        />
        <button
          type="button"
          onClick={() => void handleDetectLocation()}
          disabled={detecting || busy}
          title={t('Tự động định vị Phường/Xã hoặc địa phương hiện tại')}
          className="aura-pill-mac inline-flex shrink-0 items-center gap-1.5 rounded-xl px-3 py-2 text-[11px] font-medium text-white/85 transition hover:bg-white/15 disabled:opacity-50"
        >
          <span className={detecting ? 'animate-pulse' : ''}>⌖</span>
          <span>{detecting ? t('Đang định vị…') : t('Vị trí tôi')}</span>
        </button>
      </div>

      {open && (
        <ul
          id={listId}
          role="listbox"
          className="aura-glass-mac absolute z-30 mt-1.5 max-h-72 w-full overflow-auto rounded-2xl py-1.5 shadow-2xl"
        >
          {options.length === 0 ? (
            <li className="px-3.5 py-2.5 text-[12px] text-white/50">
              {query.trim().length < 2
                ? t('Gõ ít nhất 2 ký tự (VD: Dịch Vọng Hậu, Bến Nghé, Shibuya…)')
                : t('Không tìm thấy địa điểm phù hợp')}
            </li>
          ) : (
            options.map((place, i) => (
              <li
                key={`${place.display_name}-${place.latitude}-${place.longitude}`}
                id={`${listId}-${i}`}
                role="option"
                aria-selected={i === highlight}
                onMouseDown={(e) => {
                  e.preventDefault();
                  void choose(place);
                }}
                onMouseEnter={() => setHighlight(i)}
                className={`flex cursor-pointer items-center justify-between gap-3 px-3.5 py-2 text-[12px] transition-colors ${
                  i === highlight ? 'bg-white/12 text-white' : 'text-white/80'
                }`}
              >
                <div className="min-w-0">
                  <div className="truncate font-medium">{place.name}</div>
                  {place.admin_area && (
                    <div className="truncate text-[10px] text-white/50">{place.admin_area}</div>
                  )}
                </div>
                <div className="flex shrink-0 items-center gap-1.5">
                  <span className="rounded-md bg-white/[0.08] px-1.5 py-0.5 text-[9px] font-medium text-white/70">
                    {PLACE_TYPE_LABEL[place.place_type] ?? place.place_type}
                  </span>
                  {place.source === 'offline' && (
                    <span className="rounded-md bg-white/[0.05] px-1.5 py-0.5 text-[9px] text-white/40">
                      Offline
                    </span>
                  )}
                </div>
              </li>
            ))
          )}
        </ul>
      )}
      {searchError && <p className="mt-1 text-[10px] text-rose-300/80">{searchError}</p>}
      <p className="mt-1 text-[10px] text-white/40">
        {t('Hỗ trợ tới Phường/Xã (VN) & địa phương toàn cầu · Tự fallback Offline khi mất mạng')}
      </p>
    </div>
  );
}
