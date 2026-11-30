import React from 'react';
import ReactDOM from 'react-dom/client';
import { MotionConfig } from 'framer-motion';
import App from './App';
import { FloatingIslandRoot } from './components/layout/FloatingIslandRoot';
import { BentoDesktopWidgetsRoot } from './components/desktop/BentoDesktopWidgetsRoot';
import { ErrorBoundary } from './components/common/ErrorBoundary';
import './index.css';
import { LANGUAGE_STORAGE_KEY, locale } from './i18n';

document.documentElement.lang = locale;

// Đổi ngôn ngữ ở cửa sổ chính → các cửa sổ khác (Island, Widgets) tự tải lại với ngôn ngữ mới.
window.addEventListener('storage', (event) => {
  if (event.key === LANGUAGE_STORAGE_KEY) window.location.reload();
});

const isIslandRoute = window.location.hash === '#island';
const isWidgetsRoute = window.location.hash === '#desktop-widgets';

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    {/* Tôn trọng "Hiệu ứng hoạt ảnh" tắt trong Windows (prefers-reduced-motion) cho mọi animation framer-motion. */}
    <MotionConfig reducedMotion="user">
    <ErrorBoundary>
      {isIslandRoute ? (
        <FloatingIslandRoot />
      ) : isWidgetsRoute ? (
        <BentoDesktopWidgetsRoot />
      ) : (
        <App />
      )}
    </ErrorBoundary>
    </MotionConfig>
  </React.StrictMode>
);
