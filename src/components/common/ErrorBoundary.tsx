import { Component } from 'react';
import type { ErrorInfo, ReactNode } from 'react';
import { t } from '@/i18n';

interface Props {
  children: ReactNode;
}

interface State {
  hasError: boolean;
  error: Error | null;
}

export class ErrorBoundary extends Component<Props, State> {
  public state: State = {
    hasError: false,
    error: null,
  };

  public static getDerivedStateFromError(error: Error): State {
    return { hasError: true, error };
  }

  public componentDidCatch(error: Error, errorInfo: ErrorInfo) {
    console.error('Uncaught error in AuraDesk:', error, errorInfo);
  }

  public render() {
    if (this.state.hasError) {
      return (
        <div className="min-h-screen bg-[#07070a] text-white flex flex-col items-center justify-center p-6 text-center">
          <div className="max-w-md w-full rounded-3xl border border-red-500/20 bg-red-500/10 p-6 backdrop-blur-xl">
            <div className="inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-red-500/20 text-red-400 mb-4 text-2xl font-bold">
              !
            </div>
            <h2 className="text-lg font-bold text-white mb-2">{t('Đã xảy ra sự cố hiển thị')}</h2>
            <p className="text-xs text-white/60 mb-4 leading-relaxed">
              {this.state.error?.message || t('Lỗi không xác định trong quá trình render.')}
            </p>
            <button
              onClick={() => {
                this.setState({ hasError: false, error: null });
                window.location.reload();
              }}
              className="px-4 py-2 rounded-xl bg-white/10 hover:bg-white/20 text-xs font-semibold text-white transition-all"
            >
              {t('Tải lại trang (Reload)')}
            </button>
          </div>
        </div>
      );
    }

    return this.props.children;
  }
}
