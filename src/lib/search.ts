/** Chuẩn hóa chuỗi để so khớp không phân biệt hoa/thường và dấu tiếng Việt ("Hoàng hôn" ~ "hoang hon"). */
export function normalizeForSearch(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase()
    .trim();
}

/**
 * Mọi từ trong `query` đều phải xuất hiện ở ít nhất một trường. Truy vấn rỗng luôn khớp.
 * Trường `undefined`/`null` và mảng (tags) được hỗ trợ.
 */
export function matchesQuery(
  query: string,
  ...fields: Array<string | null | undefined | readonly string[]>
): boolean {
  const terms = normalizeForSearch(query).split(/\s+/).filter(Boolean);
  if (terms.length === 0) return true;
  const haystack = fields
    .flatMap((f) => (Array.isArray(f) ? f : [f]))
    .filter((f): f is string => typeof f === 'string' && f.length > 0)
    .map(normalizeForSearch)
    .join(' ');
  return terms.every((term) => haystack.includes(term));
}
