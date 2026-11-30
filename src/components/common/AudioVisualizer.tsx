import { t } from '@/i18n';
interface AudioVisualizerProps {
  isPlaying: boolean;
  barCount?: number;
  className?: string;
  size?: 'sm' | 'md';
}

export function AudioVisualizer({
  isPlaying,
  barCount = 4,
  className = '',
  size = 'sm',
}: AudioVisualizerProps) {
  const bars = Array.from({ length: barCount }, (_, i) => i);
  const maxHeight = size === 'sm' ? '12px' : '18px';
  const barWidth = size === 'sm' ? '2.5px' : '3.5px';

  return (
    <div
      className={`flex items-end gap-[2px] ${className}`}
      style={{ height: maxHeight }}
      title={isPlaying ? t('Đang phát âm thanh') : t('Đã tạm dừng âm thanh')}
    >
      {bars.map((index) => {
        // Different animation duration & delay for each bar for natural organic audio wave
        const duration = 0.5 + ((index * 0.17) % 0.4);
        const delay = (index * 0.12) % 0.3;

        return (
          <span
            key={index}
            className="rounded-full bg-[var(--accent)]"
            style={{
              width: barWidth,
              height: '100%',
              transformOrigin: 'bottom',
              transform: isPlaying ? 'scaleY(1)' : 'scaleY(0.2)',
              animation: isPlaying ? `audio-wave ${duration}s ease-in-out infinite alternate` : 'none',
              animationDelay: `${delay}s`,
              opacity: isPlaying ? 0.95 : 0.35,
              willChange: 'transform',
            }}
          />
        );
      })}
    </div>
  );
}
