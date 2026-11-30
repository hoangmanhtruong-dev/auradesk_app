import { useCallback, useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { AnimatePresence, motion } from 'framer-motion';
import { getVersion } from '@tauri-apps/api/app';
import logoUrl from '@/assets/auradesk-logo.png';
import {
  IconArrowRight,
  IconCloudSun,
  IconCrown,
  IconGrid,
  IconMonitor,
  IconPalette,
  IconRefresh,
  IconShield,
  IconSparkles,
} from '@/components/common/Icons';
import { isTauri } from '@/lib/env';
import { Dialog } from '@/components/common/Dialog';
import { t } from '@/i18n';

export const PUBLISHER_NAME = 'MTD Studio';

/** Tăng hậu tố khi nội dung giới thiệu thay đổi đáng kể và cần hiển thị lại cho người dùng cũ. */
const ONBOARDING_STORAGE_KEY = 'auradesk.onboarding.v1';

/** Người dùng chưa hoàn tất giới thiệu lần đầu? Bộ nhớ bị chặn/hỏng thì không làm phiền lại. */
export function shouldShowOnboarding(): boolean {
  try {
    return window.localStorage.getItem(ONBOARDING_STORAGE_KEY) === null;
  } catch {
    return false;
  }
}

function markOnboardingDone() {
  try {
    window.localStorage.setItem(ONBOARDING_STORAGE_KEY, new Date().toISOString());
  } catch {
    // Không lưu được thì lần sau có thể hiện lại — chấp nhận được.
  }
}

interface Feature {
  icon: ReactNode;
  title: string;
  text: string;
}

const FEATURES: Feature[] = [
  {
    icon: <IconPalette width={16} height={16} />,
    title: t('Giao diện & màu nhấn'),
    text: t('Đổi Sáng/Tối, màu nhấn, hình nền, con trỏ và âm thanh hệ thống.'),
  },
  {
    icon: <IconGrid width={16} height={16} />,
    title: t('Thư viện 36 bộ phối'),
    text: t('Xem trước trên desktop mô phỏng rồi áp dụng chỉ với một lần bấm.'),
  },
  {
    icon: <IconCloudSun width={16} height={16} />,
    title: t('Tự động theo ngữ cảnh'),
    text: t('Đổi giao diện theo thời tiết hoặc theo ứng dụng bạn đang mở.'),
  },
  {
    icon: <IconSparkles width={16} height={16} />,
    title: 'Preset & AuraPack',
    text: t('Lưu thiết lập yêu thích, xuất/nhập gói .aurapack để chia sẻ.'),
  },
];

const SAFETY: Feature[] = [
  {
    icon: <IconShield width={16} height={16} />,
    title: t('Không cần quyền Administrator'),
    text: t('AuraDesk chỉ thay đổi thiết lập của tài khoản Windows hiện tại.'),
  },
  {
    icon: <IconRefresh width={16} height={16} />,
    title: t('Hoàn tác bất cứ lúc nào'),
    text: t('Mỗi lần áp dụng đều được sao lưu. Dùng Undo hoặc Khôi phục gốc (Panic Revert) để quay về như ban đầu.'),
  },
  {
    icon: <IconMonitor width={16} height={16} />,
    title: t('Dữ liệu ở lại trên máy bạn'),
    text: t('Không cần tài khoản. Cấu hình và bản sao lưu được lưu cục bộ.'),
  },
];

const STEP_COUNT = 4;

interface OnboardingDialogProps {
  onFinish: (goToLibrary: boolean) => void;
}

export function OnboardingDialog({ onFinish }: OnboardingDialogProps) {
  const [step, setStep] = useState(0);
  const [direction, setDirection] = useState(1);
  const [version, setVersion] = useState<string | null>(null);
  const primaryRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!isTauri) return;
    getVersion()
      .then(setVersion)
      .catch(() => setVersion(null));
  }, []);

  const finish = useCallback(
    (goToLibrary: boolean) => {
      markOnboardingDone();
      onFinish(goToLibrary);
    },
    [onFinish]
  );

  const go = useCallback((next: number) => {
    setStep((current) => {
      const clamped = Math.min(Math.max(next, 0), STEP_COUNT - 1);
      setDirection(clamped >= current ? 1 : -1);
      return clamped;
    });
  }, []);

  useEffect(() => {
    primaryRef.current?.focus();
  }, [step]);

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'ArrowRight') go(step + 1);
      else if (e.key === 'ArrowLeft') go(step - 1);
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [finish, go, step]);

  const isLast = step === STEP_COUNT - 1;

  return (
    <Dialog
      labelledBy="onboarding-title"
      onClose={() => finish(false)}
      className="flex max-w-md flex-col overflow-hidden"
    >
        <div
          aria-hidden
          className="pointer-events-none absolute inset-x-0 top-0 h-32 opacity-60"
          style={{
            background:
              'radial-gradient(60% 100% at 50% 0%, rgb(var(--accent-rgb) / 0.35), transparent 70%)',
          }}
        />

        {!isLast && (
          <button
            type="button"
            onClick={() => finish(false)}
            className="absolute right-3 top-3 z-10 rounded-lg px-2 py-1 text-[11px] font-medium text-white/40 transition hover:bg-white/10 hover:text-white/80"
          >
            {t('Bỏ qua')}
          </button>
        )}

        <div className="relative min-h-[340px] px-6 pb-2 pt-8">
          <AnimatePresence mode="wait" initial={false} custom={direction}>
            <motion.div
              key={step}
              custom={direction}
              initial={{ opacity: 0, x: direction * 24 }}
              animate={{ opacity: 1, x: 0 }}
              exit={{ opacity: 0, x: direction * -24 }}
              transition={{ duration: 0.18, ease: 'easeOut' }}
            >
              {step === 0 && (
                <div className="flex flex-col items-center text-center">
                  <img
                    src={logoUrl}
                    alt=""
                    width={72}
                    height={72}
                    className="rounded-[18px] shadow-lg shadow-black/40"
                  />
                  <h2 id="onboarding-title" className="mt-5 text-xl font-semibold text-white">
                    {t('Chào mừng đến với AuraDesk')}
                  </h2>
                  <p className="mt-2 max-w-xs text-[13px] leading-5 text-white/55">
                    {t('Tùy biến desktop Windows theo cách của bạn — gọn nhẹ, an toàn và hoàn tác được.')}
                  </p>

                  <div className="mt-6 w-full rounded-xl border border-white/[0.08] bg-white/[0.03] px-4 py-3 text-left">
                    <div className="text-[10px] font-semibold uppercase tracking-wider text-white/35">
                      {t('Nhà phát hành')}
                    </div>
                    <div className="mt-1 flex items-center justify-between gap-3">
                      <span className="text-sm font-semibold text-white/85">{PUBLISHER_NAME}</span>
                      {version && (
                        <span className="rounded-full border border-white/10 px-2 py-0.5 text-[10px] font-medium text-white/45">
                          {t('Phiên bản')} {version}
                        </span>
                      )}
                    </div>
                    <p className="mt-1 text-[11px] leading-4 text-white/40">
                      {t('Phát hành qua Microsoft Store dành cho Windows 11.')}
                    </p>
                  </div>
                </div>
              )}

              {step === 1 && (
                <StepList
                  title={t('Bạn có thể làm gì')}
                  subtitle={t('Mọi tùy biến desktop nằm gọn trong một nơi.')}
                  items={FEATURES}
                />
              )}

              {step === 2 && (
                <StepList
                  title={t('An toàn ngay từ đầu')}
                  subtitle={t('Thử thoải mái — bạn luôn có đường quay lại.')}
                  items={SAFETY}
                />
              )}

              {step === 3 && (
                <div className="flex flex-col items-center text-center">
                  <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-amber-400/10 text-amber-300">
                    <IconCrown width={26} height={26} />
                  </span>
                  <h2 id="onboarding-title" className="mt-5 text-xl font-semibold text-white">
                    {t('Sẵn sàng bắt đầu')}
                  </h2>
                  <p className="mt-2 max-w-xs text-[13px] leading-5 text-white/55">
                    {t('Tùy biến cơ bản và 12 bộ phối luôn miễn phí. Bạn được dùng thử toàn bộ nội dung Pro trong 7 ngày đầu.')}
                  </p>
                  <ul className="mt-5 w-full space-y-2 text-left">
                    <Tip>{t('Đóng cửa sổ chính, AuraDesk sẽ chạy tiếp dưới khay hệ thống.')}</Tip>
                    <Tip>{t('Muốn thoát hẳn: bấm chuột phải biểu tượng khay → Thoát ứng dụng.')}</Tip>
                  </ul>
                </div>
              )}
            </motion.div>
          </AnimatePresence>
        </div>

        <div className="flex items-center justify-between gap-3 border-t border-white/[0.06] px-6 py-4">
          <div className="flex items-center gap-1.5" aria-label={t('Bước {0} trên {1}', step + 1, STEP_COUNT)}>
            {Array.from({ length: STEP_COUNT }, (_, i) => (
              <button
                key={i}
                type="button"
                aria-label={t('Đến bước {0}', i + 1)}
                aria-current={i === step ? 'step' : undefined}
                onClick={() => go(i)}
                className={`h-1.5 rounded-full transition-all ${
                  i === step ? 'w-5 bg-[var(--accent)]' : 'w-1.5 bg-white/20 hover:bg-white/40'
                }`}
              />
            ))}
          </div>

          <div className="flex items-center gap-2">
            {step > 0 && !isLast && (
              <button
                type="button"
                onClick={() => go(step - 1)}
                className="rounded-lg px-3 py-2 text-xs font-medium text-white/55 transition hover:bg-white/[0.06] hover:text-white"
              >
                {t('Quay lại')}
              </button>
            )}
            {isLast && (
              <button
                type="button"
                onClick={() => finish(true)}
                className="rounded-lg border border-white/10 px-3 py-2 text-xs font-medium text-white/70 transition hover:bg-white/[0.06] hover:text-white"
              >
                {t('Khám phá thư viện')}
              </button>
            )}
            <button
              ref={primaryRef}
              type="button"
              onClick={() => (isLast ? finish(false) : go(step + 1))}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[var(--accent)] px-4 py-2 text-xs font-semibold text-white transition hover:brightness-110 focus:outline-none focus-visible:ring-2 focus-visible:ring-white/60"
            >
              {isLast ? t('Bắt đầu') : step === 0 ? t('Tìm hiểu') : t('Tiếp tục')}
              {!isLast && <IconArrowRight width={13} height={13} />}
            </button>
          </div>
        </div>
    </Dialog>
  );
}

function StepList({ title, subtitle, items }: { title: string; subtitle: string; items: Feature[] }) {
  return (
    <div>
      <h2 id="onboarding-title" className="text-lg font-semibold text-white">
        {title}
      </h2>
      <p className="mt-1 text-[12px] text-white/45">{subtitle}</p>
      <ul className="mt-5 space-y-3">
        {items.map((item) => (
          <li key={item.title} className="flex gap-3">
            <span className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-[rgb(var(--accent-rgb)/0.15)] text-[var(--accent)]">
              {item.icon}
            </span>
            <div>
              <div className="text-[13px] font-semibold text-white/85">{item.title}</div>
              <div className="mt-0.5 text-[12px] leading-[18px] text-white/45">{item.text}</div>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}

function Tip({ children }: { children: ReactNode }) {
  return (
    <li className="flex gap-2 rounded-lg border border-white/[0.06] bg-white/[0.02] px-3 py-2 text-[12px] leading-[18px] text-white/55">
      <span className="mt-[7px] h-1 w-1 shrink-0 rounded-full bg-[var(--accent)]" />
      <span>{children}</span>
    </li>
  );
}
