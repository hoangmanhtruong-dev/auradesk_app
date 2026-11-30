import { invoke as tauriInvoke, type InvokeArgs } from '@tauri-apps/api/core';
import { translateBackendMessage } from '@/i18n';

/**
 * `invoke` của Tauri + dịch thông báo lỗi từ backend sang ngôn ngữ hiện tại.
 * Giữ nguyên kiểu lỗi (chuỗi) như Tauri để code gọi hiện có không phải đổi.
 */
export async function invoke<T>(cmd: string, args?: InvokeArgs): Promise<T> {
  try {
    return await tauriInvoke<T>(cmd, args);
  } catch (err) {
    if (typeof err === 'string') throw translateBackendMessage(err);
    if (err instanceof Error) throw new Error(translateBackendMessage(err.message));
    throw err;
  }
}
