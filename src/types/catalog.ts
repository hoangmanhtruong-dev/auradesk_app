export interface CursorRoleInfo {
  path: string;
  hotspot: [number, number];
  width: number;
  height: number;
}

export interface IconItemInfo {
  id: string;
  path: string;
  preview: string;
}

export interface AssetItem {
  id: string;
  kind: 'color' | 'wallpaper' | 'cursor' | 'icon' | string;
  name: string;
  version?: string;
  preview: string;
  tags?: string[];
  author?: string;
  source?: string;
  license?: string;
  attribution?: string;
  color?: string;
  group?: string;
  path?: string;
  width?: number;
  height?: number;
  mode?: 'Dark' | 'Light' | string;
  roles?: Record<string, CursorRoleInfo>;
  icons?: IconItemInfo[];
  sha256?: Record<string, string>;
}

export interface CollectionItem {
  id: string;
  name: string;
  /** Hạng bản quyền bắt buộc; catalog cũ không có → suy ra từ tag `cloud`. */
  tier?: 'free' | 'pro' | string;
  subtitle?: string;
  category?: string;
  category_title?: string;
  version?: string;
  tags?: string[];
  mode: 'Dark' | 'Light' | string;
  color: string;
  accent?: string;
  wallpaper: string;
  cursor: string;
  icon?: string;
  icons?: string;
  preview: string;
  author?: string;
  source?: string;
  license?: string;
  attribution?: string;
}

export interface CatalogManifest {
  schema_version: number;
  version: string;
  assets: AssetItem[];
  collections: CollectionItem[];
}

/** Khớp `CollectionItem::required_tier` phía Rust (giá trị lạ → coi như Pro). */
export function collectionRequiresPro(collection: CollectionItem): boolean {
  const tier = collection.tier?.trim().toLowerCase();
  if (tier) return tier !== 'free';
  return collection.tags?.some((t) => t.toLowerCase() === 'cloud') ?? false;
}
