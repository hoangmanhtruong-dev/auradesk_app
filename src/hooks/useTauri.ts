import { appInit, appPanicRevert } from '@/lib/api';

export function useTauri() {
  return {
    init: appInit,
    panicRevert: appPanicRevert,
  };
}
