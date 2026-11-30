// AuraDesk Procedural Ambient Sound Engine (Web Audio API)
// 100% Offline, 0 MB audio downloads, infinite non-repeating natural loops

export type AmbientSoundType = 'rain' | 'fire' | 'wind' | 'keyboard';

interface ChannelNodes {
  gain: GainNode;
  audioNodes: AudioNode[];
  intervals: number[];
}

class AmbientEngine {
  private ctx: AudioContext | null = null;
  private masterGain: GainNode | null = null;
  private channels: Partial<Record<AmbientSoundType, ChannelNodes>> = {};
  private isPlaying = false;
  private volumes: Record<AmbientSoundType, number> = {
    rain: 0.6,
    fire: 0.4,
    wind: 0.5,
    keyboard: 0.5,
  };
  private activeSounds: Record<AmbientSoundType, boolean> = {
    rain: false,
    fire: false,
    wind: false,
    keyboard: false,
  };

  private initContext(): AudioContext | null {
    if (typeof window === 'undefined') return null;
    if (!this.ctx) {
      const AudioCtx =
        window.AudioContext ||
        (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      if (AudioCtx) {
        this.ctx = new AudioCtx();
        this.masterGain = this.ctx.createGain();
        this.masterGain.gain.setValueAtTime(0.8, this.ctx.currentTime);
        this.masterGain.connect(this.ctx.destination);
      }
    }
    if (this.ctx && this.ctx.state === 'suspended') {
      void this.ctx.resume();
    }
    return this.ctx;
  }

  // 1. Tạo Rain Generator: Pink Noise + Bandpass + micro raindrop clicks
  private startRain(ctx: AudioContext, master: GainNode): ChannelNodes {
    const channelGain = ctx.createGain();
    channelGain.gain.setValueAtTime(this.volumes.rain, ctx.currentTime);
    channelGain.connect(master);

    // Pink noise buffer (2 seconds loop)
    const bufferSize = ctx.sampleRate * 2;
    const noiseBuffer = ctx.createBuffer(1, bufferSize, ctx.sampleRate);
    const output = noiseBuffer.getChannelData(0);
    let b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
    for (let i = 0; i < bufferSize; i++) {
      const white = Math.random() * 2 - 1;
      b0 = 0.99886 * b0 + white * 0.0555179;
      b1 = 0.99332 * b1 + white * 0.0750759;
      b2 = 0.96900 * b2 + white * 0.1538520;
      b3 = 0.86650 * b3 + white * 0.3104856;
      b4 = 0.55000 * b4 + white * 0.5329522;
      b5 = -0.7616 * b5 - white * 0.0168980;
      output[i] = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362) * 0.08;
      b6 = white * 0.115926;
    }

    const whiteNoise = ctx.createBufferSource();
    whiteNoise.buffer = noiseBuffer;
    whiteNoise.loop = true;

    // Filters for soothing rain spectrum (highpass 500Hz + lowpass 3800Hz)
    const hp = ctx.createBiquadFilter();
    hp.type = 'highpass';
    hp.frequency.setValueAtTime(450, ctx.currentTime);

    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.setValueAtTime(3200, ctx.currentTime);

    whiteNoise.connect(hp);
    hp.connect(lp);
    lp.connect(channelGain);
    whiteNoise.start();

    // Micro raindrop random impulses
    const interval = window.setInterval(() => {
      if (!this.isPlaying || !this.activeSounds.rain || !this.ctx) return;
      try {
        const drop = this.ctx.createOscillator();
        const dropGain = this.ctx.createGain();
        const now = this.ctx.currentTime;
        const freq = 1200 + Math.random() * 1400;

        drop.type = 'sine';
        drop.frequency.setValueAtTime(freq, now);
        drop.frequency.exponentialRampToValueAtTime(freq * 0.4, now + 0.025);

        dropGain.gain.setValueAtTime(0.015 * Math.random(), now);
        dropGain.gain.exponentialRampToValueAtTime(0.0001, now + 0.025);

        drop.connect(dropGain);
        dropGain.connect(channelGain);

        drop.start(now);
        drop.stop(now + 0.026);
      } catch {
        // ignore
      }
    }, 90);

    return {
      gain: channelGain,
      audioNodes: [whiteNoise, hp, lp, channelGain],
      intervals: [interval],
    };
  }

  // 2. Tạo Fire Generator: Low rumble + sharp random wood crackles
  private startFire(ctx: AudioContext, master: GainNode): ChannelNodes {
    const channelGain = ctx.createGain();
    channelGain.gain.setValueAtTime(this.volumes.fire, ctx.currentTime);
    channelGain.connect(master);

    // Brown noise for burning bed rumble
    const bufferSize = ctx.sampleRate * 2;
    const noiseBuffer = ctx.createBuffer(1, bufferSize, ctx.sampleRate);
    const output = noiseBuffer.getChannelData(0);
    let lastOut = 0.0;
    for (let i = 0; i < bufferSize; i++) {
      const white = Math.random() * 2 - 1;
      output[i] = (lastOut + 0.02 * white) / 1.02;
      lastOut = output[i];
      output[i] *= 0.8;
    }

    const brownNoise = ctx.createBufferSource();
    brownNoise.buffer = noiseBuffer;
    brownNoise.loop = true;

    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.setValueAtTime(260, ctx.currentTime);

    brownNoise.connect(lp);
    lp.connect(channelGain);
    brownNoise.start();

    // Wood crackle pop burst generator
    const interval = window.setInterval(() => {
      if (!this.isPlaying || !this.activeSounds.fire || !this.ctx) return;
      if (Math.random() > 0.45) return; // 45% chance per interval for natural irregularity
      try {
        const now = this.ctx.currentTime;
        const osc = this.ctx.createOscillator();
        const crackleGain = this.ctx.createGain();

        osc.type = 'triangle';
        osc.frequency.setValueAtTime(1200 + Math.random() * 2000, now);

        const crackleVol = (0.02 + Math.random() * 0.06) * this.volumes.fire;
        crackleGain.gain.setValueAtTime(crackleVol, now);
        crackleGain.gain.exponentialRampToValueAtTime(0.0001, now + 0.015);

        osc.connect(crackleGain);
        crackleGain.connect(channelGain);

        osc.start(now);
        osc.stop(now + 0.016);
      } catch {
        // ignore
      }
    }, 180);

    return {
      gain: channelGain,
      audioNodes: [brownNoise, lp, channelGain],
      intervals: [interval],
    };
  }

  // 3. Tạo Wind Generator: Sweeping resonant bandpass with slow LFO
  private startWind(ctx: AudioContext, master: GainNode): ChannelNodes {
    const channelGain = ctx.createGain();
    channelGain.gain.setValueAtTime(this.volumes.wind, ctx.currentTime);
    channelGain.connect(master);

    const bufferSize = ctx.sampleRate * 2;
    const noiseBuffer = ctx.createBuffer(1, bufferSize, ctx.sampleRate);
    const output = noiseBuffer.getChannelData(0);
    for (let i = 0; i < bufferSize; i++) {
      output[i] = (Math.random() * 2 - 1) * 0.12;
    }

    const noise = ctx.createBufferSource();
    noise.buffer = noiseBuffer;
    noise.loop = true;

    // Resonant bandpass filter
    const bp = ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.setValueAtTime(320, ctx.currentTime);
    bp.Q.setValueAtTime(2.2, ctx.currentTime);

    // LFO for natural wind swells
    const lfo = ctx.createOscillator();
    const lfoGain = ctx.createGain();
    lfo.type = 'sine';
    lfo.frequency.setValueAtTime(0.18, ctx.currentTime); // ~5.5s cycle
    lfoGain.gain.setValueAtTime(180, ctx.currentTime); // mod range +/- 180Hz

    lfo.connect(lfoGain);
    lfoGain.connect(bp.frequency);

    noise.connect(bp);
    bp.connect(channelGain);

    noise.start();
    lfo.start();

    return {
      gain: channelGain,
      audioNodes: [noise, bp, lfo, lfoGain, channelGain],
      intervals: [],
    };
  }

  // 4. Tạo Keyboard Generator: Snappy crisp typing clicks
  private startKeyboard(ctx: AudioContext, master: GainNode): ChannelNodes {
    const channelGain = ctx.createGain();
    channelGain.gain.setValueAtTime(this.volumes.keyboard, ctx.currentTime);
    channelGain.connect(master);

    const interval = window.setInterval(() => {
      if (!this.isPlaying || !this.activeSounds.keyboard || !this.ctx) return;
      if (Math.random() > 0.6) return;
      try {
        const now = this.ctx.currentTime;
        const osc = this.ctx.createOscillator();
        const keyGain = this.ctx.createGain();

        const baseFreq = 800 + Math.random() * 600;
        osc.type = 'sine';
        osc.frequency.setValueAtTime(baseFreq, now);
        osc.frequency.exponentialRampToValueAtTime(baseFreq * 0.4, now + 0.012);

        keyGain.gain.setValueAtTime(0.04 * this.volumes.keyboard, now);
        keyGain.gain.exponentialRampToValueAtTime(0.0001, now + 0.014);

        osc.connect(keyGain);
        keyGain.connect(channelGain);

        osc.start(now);
        osc.stop(now + 0.015);
      } catch {
        // ignore
      }
    }, 140);

    return {
      gain: channelGain,
      audioNodes: [channelGain],
      intervals: [interval],
    };
  }

  private teardownChannel(type: AmbientSoundType): void {
    const ch = this.channels[type];
    if (!ch) return;
    delete this.channels[type];

    for (const id of ch.intervals) {
      window.clearInterval(id);
    }
    for (const node of ch.audioNodes) {
      try {
        if ('stop' in node && typeof (node as AudioScheduledSourceNode).stop === 'function') {
          (node as AudioScheduledSourceNode).stop();
        }
      } catch {
        // already stopped
      }
      try {
        node.disconnect();
      } catch {
        // already disconnected
      }
    }
  }

  public setSoundActive(type: AmbientSoundType, active: boolean): void {
    this.activeSounds[type] = active;
    const ctx = this.initContext();
    if (!ctx || !this.masterGain) return;

    if (active) {
      if (!this.channels[type]) {
        if (type === 'rain') this.channels.rain = this.startRain(ctx, this.masterGain);
        if (type === 'fire') this.channels.fire = this.startFire(ctx, this.masterGain);
        if (type === 'wind') this.channels.wind = this.startWind(ctx, this.masterGain);
        if (type === 'keyboard') this.channels.keyboard = this.startKeyboard(ctx, this.masterGain);
      }
      const ch = this.channels[type];
      if (ch) {
        ch.gain.gain.setTargetAtTime(this.volumes[type], ctx.currentTime, 0.06);
      }
      this.isPlaying = true;
    } else {
      this.teardownChannel(type);
      if (!Object.values(this.activeSounds).some(Boolean)) {
        this.isPlaying = false;
      }
    }
  }

  public setVolume(type: AmbientSoundType, volume: number): void {
    const clamped = Math.max(0, Math.min(1, volume));
    this.volumes[type] = clamped;
    const ch = this.channels[type];
    if (ch && this.ctx && this.activeSounds[type]) {
      ch.gain.gain.setTargetAtTime(clamped, this.ctx.currentTime, 0.04);
    }
  }

  public getVolume(type: AmbientSoundType): number {
    return this.volumes[type];
  }

  public isSoundPlaying(type: AmbientSoundType): boolean {
    return this.activeSounds[type];
  }

  public isAnyPlaying(): boolean {
    return Object.values(this.activeSounds).some(Boolean);
  }

  public stopAll(): void {
    (Object.keys(this.activeSounds) as AmbientSoundType[]).forEach((t) => {
      this.setSoundActive(t, false);
    });
    this.isPlaying = false;
  }
}

export const ambientEngine = new AmbientEngine();
