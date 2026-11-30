import { useEffect } from 'react';
import { toast } from '@/stores/toastStore';

/**
 * Chuyển thông báo trạng thái kiểu cũ (chuỗi trong store) thành toast mỗi khi giá trị đổi.
 * `isError` cho các store chỉ có một trường thông báo chung.
 */
export function useStatusToasts(
  status: string | null | undefined,
  error?: string | null,
  isError: (message: string) => boolean = () => false
) {
  useEffect(() => {
    if (!status) return;
    if (isError(status)) toast.error(status);
    else toast.success(status);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [status]);

  useEffect(() => {
    if (error) toast.error(error);
  }, [error]);
}
