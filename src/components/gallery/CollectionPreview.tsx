import { useState } from 'react';
import { convertFileSrc } from '@tauri-apps/api/core';
import { t } from '@/i18n';
import { isTauri } from '@/lib/env';
import { invoke } from '@/lib/invoke';
import { useCatalogStore } from '@/stores/catalogStore';
import { useTheme } from '@/hooks/useTheme';
import { collectionRequiresPro, type CollectionItem } from '@/types/catalog';

const components = [
  ['apply_wallpaper', t('Hình nền')],
  ['apply_accent', t('Màu nhấn')],
  ['apply_theme', t('Chế độ Windows')],
  ['apply_cursor', t('Con trỏ')],
] as const;

interface Props {
  collection: CollectionItem;
  imageUrl: (path: string) => string;
  hasProAccess: boolean;
  proPrice?: string;
  onPurchase?: () => void;
}

export function CollectionPreview({ collection, imageUrl, hasProAccess, proPrice, onPurchase }: Props) {
  const [parts, setParts] = useState({
    apply_wallpaper: true, apply_accent: true, apply_theme: true, apply_cursor: false,
  });
  const [applyFolder, setApplyFolder] = useState(false);
  const [folder, setFolder] = useState('');
  const [folderError, setFolderError] = useState('');
  const { previewState, applyCollection, undoLastApply, hasUndo, isApplying, applyError, applyMessage } =
    useCatalogStore();
  const { mode: currentMode, accent: currentAccent, wallpaperPath } = useTheme();
  const isPro = collectionRequiresPro(collection);
  const locked = isPro && !hasProAccess;
  const mode = parts.apply_theme ? collection.mode : currentMode;
  const accent = parts.apply_accent ? collection.color : `rgb(${currentAccent.r} ${currentAccent.g} ${currentAccent.b})`;
  const wallpaper = parts.apply_wallpaper
    ? imageUrl(previewState?.wallpaperPath ?? collection.preview)
    : isTauri && wallpaperPath ? convertFileSrc(wallpaperPath) : undefined;
  const canApply = (!applyFolder || folder.trim()) && (applyFolder || Object.values(parts).some(Boolean));

  async function pickFolder() {
    try {
      setFolderError('');
      const path = await invoke<string | null>('folder_pick_directory');
      if (path) setFolder(path);
    } catch (error) {
      setFolderError(String(error));
    }
  }

  return (
    <section id="collection-preview" className="aura-collection-preview" tabIndex={-1} aria-labelledby="collection-preview-title">
      <div className="aura-preview-heading">
        <span>{t('Xem trước desktop')}</span>
        <span className="aura-tier-pill">{isPro ? 'Pro' : t('Miễn phí')}</span>
      </div>
      <div className="aura-desktop-scene" data-mode={mode.toLowerCase()} aria-hidden="true">
        {wallpaper && <img src={wallpaper} alt="" />}
        <div className="aura-desktop-window">{t('Tệp')}<span /></div>
        <div className="aura-desktop-taskbar"><span style={{ color: accent }}>▦</span><span>⌕</span><span>▰</span></div>
      </div>
      <div className="aura-preview-heading">
        <h2 id="collection-preview-title">{collection.name}</h2>
        <span>{mode === 'Dark' ? t('Chế độ tối') : t('Chế độ sáng')} <i style={{ backgroundColor: accent }} /></span>
      </div>
      <fieldset disabled={isApplying || locked} className="aura-preview-parts">
        <legend>{t('Thành phần áp dụng')}</legend>
        <div>
          {components.map(([key, label]) => (
            <label key={key}>
              <input type="checkbox" checked={parts[key]} onChange={(e) => {
                const checked = e.target.checked;
                setParts((current) => ({ ...current, [key]: checked }));
              }} />
              {label}
            </label>
          ))}
          {(collection.icon || collection.icons) && (
            <label>
              <input type="checkbox" checked={applyFolder} onChange={(e) => setApplyFolder(e.target.checked)} />
              {t('Icon thư mục')}
            </label>
          )}
        </div>
        {applyFolder && (
          <div className="aura-preview-folder">
            <input value={folder} onChange={(e) => setFolder(e.target.value)} aria-label={t('Đường dẫn thư mục')} />
            <button type="button" onClick={() => void pickFolder()} disabled={!isTauri}>{t('Chọn thư mục')}</button>
          </div>
        )}
      </fieldset>
      <div className="aura-preview-actions">
        {locked ? (
          onPurchase && (
            <button className="aura-primary-action" type="button" onClick={onPurchase}>
              {t('Nâng cấp Pro{0}', proPrice ? ` · ${proPrice}` : '')}
            </button>
          )
        ) : (
          <button
            className="aura-primary-action"
            type="button"
            disabled={!canApply || isApplying}
            onClick={() => void applyCollection({
              collection_id: collection.id, ...parts, target_folder_path: applyFolder ? folder.trim() : null,
            })}
          >
            {isApplying ? t('Đang áp dụng...') : t('Áp dụng bộ phối')}
          </button>
        )}
        <button type="button" disabled={!hasUndo || isApplying} onClick={() => void undoLastApply()}>
          {t('Hoàn tác lần cuối')}
        </button>
      </div>
      {locked && <p className="aura-preview-status">{onPurchase ? t('Bộ phối này thuộc gói Pro.') : t('Bộ phối này thuộc gói Pro. Gói Pro hiện chưa mở bán.')}</p>}
      {(folderError || applyError) && <p role="alert" className="aura-preview-error">{folderError || applyError}</p>}
      {applyMessage && <p role="status" className="aura-preview-status">{applyMessage}</p>}
    </section>
  );
}
