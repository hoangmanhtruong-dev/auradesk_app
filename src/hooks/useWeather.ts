import { useShallow } from 'zustand/react/shallow';
import { useWeatherStore } from '@/stores/weatherStore';

export function useWeather() {
  return useWeatherStore(
    useShallow((store) => ({
      temperatureC: store.temperatureC,
      state: store.state,
      isDay: store.isDay,
      lastUpdated: store.lastUpdated,
      isLoading: store.isLoading,
      error: store.error,
      refreshWeather: store.refreshWeather,
    }))
  );
}
