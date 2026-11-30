import { useEffect } from 'react';
import { Card } from '@/components/common/Card';
import { IconCheck, IconClock, IconCrown, IconRefresh, IconShield } from '@/components/common/Icons';
import { useLicense } from '@/hooks/useLicense';
import { isTauri } from '@/lib/env';
import type { StoreLicenseResponse } from '@/lib/api';
import { PRO_STORE_PRODUCT_ID } from '@/stores/licenseStore';
import { localeTag, t } from '@/i18n';

const PURCHASE_STATUS_TEXT: Record<string, { text: string; ok: boolean }> = {
  Succeeded: { text: t('Mua thành công. Cảm ơn bạn đã ủng hộ AuraDesk!'), ok: true },
  AlreadyPurchased: { text: t('Bạn đã sở hữu gói Pro — đã khôi phục bản quyền.'), ok: true },
  NotPurchased: { text: t('Giao dịch đã bị hủy.'), ok: false },
  NetworkError: { text: t('Không kết nối được Microsoft Store. Vui lòng thử lại.'), ok: false },
  ServerError: { text: t('Microsoft Store đang gặp sự cố. Vui lòng thử lại sau.'), ok: false },
  NotAvailable: { text: t('Gói Pro hiện chưa mở bán trên Microsoft Store.'), ok: false },
};

const TIER_META: Record<
  StoreLicenseResponse['tier'],
  { label: string; hint: string; badge: string }
> = {
  Free: {
    label: t('Miễn phí'),
    hint: t('Các tính năng cơ bản'),
    badge: 'border-white/10 bg-white/[0.05] text-white/60',
  },
  Trial: {
    label: t('Dùng thử Pro 7 ngày'),
    hint: t('Hết hạn, AuraDesk tự chuyển về gói Miễn phí.'),
    badge: 'border-indigo-300/30 bg-indigo-400/15 text-indigo-100',
  },
  Subscription: {
    label: 'Subscription',
    hint: t('Gia hạn theo tháng'),
    badge: 'text-[var(--accent)]',
  },
  ProLifetime: {
    label: t('Pro Vĩnh viễn'),
    hint: t('Sở hữu trọn đời'),
    badge: 'border-amber-400/30 bg-amber-400/10 text-amber-300',
  },
};

function formatExpiry(value: string | null) {
  if (!value) return null;
  const seconds = Number.parseInt(value, 10);
  if (!Number.isFinite(seconds)) return null;
  const date = new Date(seconds * 1000);
  if (Number.isNaN(date.getTime())) return null;
  return date.toLocaleString(localeTag, { dateStyle: 'medium', timeStyle: 'short' });
}

export function LicenseStatus() {
  const {
    tier,
    isActive,
    expiresAt,
    addOns,
    isLoading,
    purchaseStatus,
    purchaseError,
    proOffer,
    fetchLicense,
    fetchProOffer,
    purchase,
  } = useLicense();
  const meta = TIER_META[tier];
  const expiry = formatExpiry(expiresAt);
  // Chỉ hiển thị nút mua khi Microsoft Store xác nhận add-on đang mở bán (tránh luồng thanh toán hỏng).
  const canUpgrade = isTauri && proOffer !== null && (tier === 'Free' || tier === 'Trial');
  const statusInfo = purchaseStatus
    ? PURCHASE_STATUS_TEXT[purchaseStatus] ?? { text: t('Trạng thái giao dịch: {0}', purchaseStatus), ok: false }
    : null;

  useEffect(() => {
    if (isTauri) void fetchProOffer();
  }, [fetchProOffer]);

  return (
    <Card
      title={t('Bản quyền')}
      icon={<IconCrown width={16} height={16} />}
      className="h-full"
      action={
        <button
          onClick={() => void fetchLicense()}
          disabled={isLoading}
          title={t('Kiểm tra bản quyền')}
          className="flex h-8 w-8 items-center justify-center rounded-lg text-white/35 transition-colors hover:bg-white/[0.06] hover:text-white/70 disabled:opacity-40"
        >
          <IconRefresh width={15} height={15} className={isLoading ? 'animate-spin' : ''} />
        </button>
      }
    >
      <div
        className={`inline-flex items-center gap-2 rounded-full border px-2.5 py-1 text-[11px] font-semibold ${meta.badge}`}
        style={
          tier === 'Subscription'
            ? {
                borderColor: 'rgb(var(--accent-rgb) / 0.3)',
                backgroundColor: 'rgb(var(--accent-rgb) / 0.1)',
              }
            : undefined
        }
      >
        <IconCrown width={12} height={12} />
        {meta.label}
      </div>

      <div className="mt-4 text-[13px] font-medium text-white/75">
        {isActive ? t('Bản quyền đang hoạt động') : t('Chưa kích hoạt')}
      </div>
      <div className="mt-0.5 text-[11px] text-white/30">{meta.hint}</div>

      <div className="mt-4 space-y-2">
        <div className="flex items-center justify-between rounded-lg border border-white/[0.06] bg-white/[0.02] px-3 py-2">
          <span className="inline-flex items-center gap-1.5 text-[11px] text-white/35">
            <IconCheck width={12} height={12} />
            {t('Trạng thái')}
          </span>
          <span
            className={`text-[11px] font-medium ${
              isActive ? 'text-emerald-400' : 'text-white/40'
            }`}
          >
            {isActive ? t('Đã kích hoạt') : t('Chưa kích hoạt')}
          </span>
        </div>
        <div className="flex items-center justify-between rounded-lg border border-white/[0.06] bg-white/[0.02] px-3 py-2">
          <span className="inline-flex items-center gap-1.5 text-[11px] text-white/35">
            <IconClock width={12} height={12} />
            {t('Hết hạn')}
          </span>
          <span className="text-[11px] font-medium text-white/65">{expiry ?? t('Không giới hạn')}</span>
        </div>
        <div className="flex items-center justify-between rounded-lg border border-white/[0.06] bg-white/[0.02] px-3 py-2">
          <span className="inline-flex items-center gap-1.5 text-[11px] text-white/35">
            <IconShield width={12} height={12} />
            Add-on
          </span>
          <span className="text-[11px] font-medium text-white/65">{addOns.length} {t('đã mua')}</span>
        </div>
      </div>

      {canUpgrade && (
        <div className="mt-4 rounded-xl border border-amber-400/20 bg-amber-400/[0.05] p-3">
          <div className="text-xs font-semibold text-amber-200">
            {t('Mở khóa trọn bộ 24 bộ phối Cloud / Pro')}
          </div>
          <p className="mt-1 text-[11px] leading-4 text-white/50">
            {t('Thanh toán an toàn trực tiếp qua Microsoft Store bằng tài khoản Microsoft của bạn.')}
          </p>
          <button
            type="button"
            disabled={isLoading}
            onClick={() => void purchase(PRO_STORE_PRODUCT_ID)}
            className="mt-3 inline-flex w-full items-center justify-center gap-1.5 rounded-lg bg-[var(--accent)] px-3 py-2 text-xs font-semibold text-white transition hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-50"
          >
            <IconCrown width={13} height={13} />
            {isLoading
              ? t('Đang kết nối Microsoft Store...')
              : t('Nâng cấp Pro{0}', proOffer?.formatted_price ? ` · ${proOffer.formatted_price}` : '')}
          </button>
          {statusInfo && (
            <div className={`mt-2 text-[11px] ${statusInfo.ok ? 'text-emerald-300' : 'text-amber-200'}`}>
              {statusInfo.text}
            </div>
          )}
          {purchaseError && (
            <div className="mt-2 text-[11px] leading-4 text-rose-300">
              {purchaseError}
            </div>
          )}
        </div>
      )}

    </Card>
  );
}
