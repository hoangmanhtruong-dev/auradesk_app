import { useEffect, useState, useCallback, useRef } from 'react';
import { mediaGetState, mediaControl, type MediaStateResponse } from '@/lib/api';
import { playClickSound } from '@/lib/sound';
import { useSmartContextStore } from '@/stores/smartContextStore';

export function useMedia() {
  const isGameMode = useSmartContextStore((s) => s.status.is_game_mode);
  const [media, setMedia] = useState<MediaStateResponse>({
    is_playing: false,
    title: '',
    artist: '',
    album: '',
    has_session: false,
  });
  const [isLoading, setIsLoading] = useState(false);
  const isMounted = useRef(true);

  const fetchState = useCallback(async () => {
    try {
      const state = await mediaGetState();
      if (isMounted.current) {
        setMedia(state);
      }
    } catch {
      // Ignore background media fetch errors
    }
  }, []);

  useEffect(() => {
    isMounted.current = true;
    // Tạm dừng polling media khi Game Mode (Fullscreen Freeze) đang hoạt động
    if (isGameMode) {
      return () => {
        isMounted.current = false;
      };
    }
    void fetchState();
    const interval = setInterval(() => {
      void fetchState();
    }, 1500);

    return () => {
      isMounted.current = false;
      clearInterval(interval);
    };
  }, [fetchState, isGameMode]);

  const control = async (action: string) => {
    playClickSound();
    setIsLoading(true);
    try {
      // Optimistic state update for instant UI feedback
      if (action === 'play_pause') {
        setMedia((prev) => ({ ...prev, is_playing: !prev.is_playing }));
      }
      await mediaControl(action);
      // Re-fetch after brief delay to catch player state
      setTimeout(() => void fetchState(), 250);
    } catch {
      void fetchState();
    } finally {
      setIsLoading(false);
    }
  };

  return {
    media,
    isLoading,
    isPlaying: media.is_playing,
    hasSession: media.has_session,
    playPause: () => control('play_pause'),
    next: () => control('next'),
    prev: () => control('prev'),
    volumeUp: () => control('volume_up'),
    volumeDown: () => control('volume_down'),
    volumeMute: () => control('volume_mute'),
    refresh: fetchState,
  };
}
