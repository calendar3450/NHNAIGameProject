# -*- coding: utf-8 -*-
"""Generate retro SFX wavs via sfxr-style synthesis (stdlib only, deterministic).

Usage: python make_sfx.py [out_dir]   (default: Assets/Audio/SFX)
"""
import math, os, random, struct, sys, wave

SR = 44100


def synth_layer(p, rng):
    """Render one layer to a float sample list.

    Layer keys (all optional except wave/f0):
      wave: 'square' | 'saw' | 'tri' | 'sine' | 'noise'
      f0, f1: start/end frequency Hz (exponential slide)
      duty: square duty cycle (default 0.5)
      attack, sustain, decay: envelope seconds
      vib: (depth_hz, rate_hz)
      arp: (jump_time_sec, freq_mult)  # sfxr-style pitch jump
      lpf: (cutoff0_hz, cutoff1_hz)    # one-pole, exponential sweep
      hpf: cutoff_hz
      gain: layer mix gain (default 1.0)
      curve: decay envelope exponent (default 1.0 linear; 2~4 = punchy exp-like)
      delay: silence seconds prepended before the layer starts (multi-event SFX)
    """
    attack = p.get('attack', 0.0)
    sustain = p.get('sustain', 0.0)
    decay = p.get('decay', 0.1)
    dur = attack + sustain + decay
    n = int(dur * SR)
    f0 = p['f0']
    f1 = p.get('f1', f0)
    duty = p.get('duty', 0.5)
    vib = p.get('vib')
    arp = p.get('arp')
    lpf = p.get('lpf')
    hpf = p.get('hpf')
    gain = p.get('gain', 1.0)
    curve = p.get('curve', 1.0)
    wave_type = p['wave']

    out = []
    phase = 0.0
    lp = 0.0
    hp_lp = 0.0
    noise_val = 0.0
    for i in range(n):
        t = i / SR
        f = f0 * (f1 / f0) ** (t / dur)
        if vib:
            f += vib[0] * math.sin(2 * math.pi * vib[1] * t)
        if arp and t >= arp[0]:
            f *= arp[1]
        phase += f / SR

        if wave_type == 'square':
            s = 1.0 if (phase % 1.0) < duty else -1.0
        elif wave_type == 'saw':
            s = 2.0 * (phase % 1.0) - 1.0
        elif wave_type == 'tri':
            fp = phase % 1.0
            s = 4.0 * fp - 1.0 if fp < 0.5 else 3.0 - 4.0 * fp
        elif wave_type == 'sine':
            s = math.sin(2 * math.pi * phase)
        else:  # noise, re-sampled at the oscillator frequency so it can be "pitched"
            if phase >= 1.0:
                phase %= 1.0
                noise_val = rng.uniform(-1.0, 1.0)
            s = noise_val if f < SR / 2 else rng.uniform(-1.0, 1.0)

        if lpf:
            c = lpf[0] * (lpf[1] / lpf[0]) ** (t / dur)
            a = 1.0 - math.exp(-2.0 * math.pi * c / SR)
            lp += a * (s - lp)
            s = lp
        if hpf:
            a = 1.0 - math.exp(-2.0 * math.pi * hpf / SR)
            hp_lp += a * (s - hp_lp)
            s = s - hp_lp

        if t < attack:
            env = t / attack
        elif t < attack + sustain:
            env = 1.0
        else:
            env = max(0.0, 1.0 - (t - attack - sustain) / decay) ** curve
        out.append(s * env * gain)
    delay = p.get('delay', 0.0)
    return [0.0] * int(delay * SR) + out if delay > 0 else out


def mix(layers, rng):
    rendered = [synth_layer(p, rng) for p in layers]
    n = max(len(r) for r in rendered)
    return [sum(r[i] for r in rendered if i < len(r)) for i in range(n)]


def normalize(samples, peak=0.85):
    m = max(abs(s) for s in samples) or 1.0
    k = peak / m
    return [s * k for s in samples]


def declick(samples, fade_ms=3):
    n = min(int(SR * fade_ms / 1000), len(samples))
    for i in range(n):
        g = i / n
        samples[i] *= g
        samples[-1 - i] *= g
    return samples


def make_loopable(samples, xfade_sec=0.1):
    """Equal-power crossfade of the tail into the head, then trim the tail."""
    nx = int(xfade_sec * SR)
    body = len(samples) - nx
    out = samples[:body]
    for i in range(nx):
        g = i / nx
        out[i] = out[i] * math.sin(g * math.pi / 2) + samples[body + i] * math.cos(g * math.pi / 2)
    return out


def write_wav(path, samples):
    frames = b''.join(struct.pack('<h', max(-32767, min(32767, int(s * 32767)))) for s in samples)
    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(frames)


# 세 번째 요소는 옵션: {'loop': True} 루프 후처리, {'drive': n} 소프트 클리핑(tanh) 왜곡
SOUNDS = [
    # 실총 "탕" 구조: 크랙(고역 파열) + 몸통(저역 스윕) + 저음 펀치 + 잔향 꼬리, 지수 감쇠 + 드라이브
    ('pistol_shot', [
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'decay': 0.03, 'hpf': 1500,
         'curve': 2.0, 'gain': 1.3},
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'decay': 0.25, 'lpf': (3500, 250),
         'curve': 3.0},
        {'wave': 'sine', 'f0': 160, 'f1': 55, 'decay': 0.12, 'curve': 2.0, 'gain': 0.9},
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'attack': 0.01, 'decay': 0.35,
         'lpf': (1200, 350), 'curve': 2.0, 'gain': 0.25},
    ], {'drive': 2.5}),
    ('flamethrower_loop', [
        {'wave': 'noise', 'f0': 3500, 'f1': 3500, 'sustain': 0.8, 'decay': 0.05, 'lpf': (2600, 2600)},
        {'wave': 'noise', 'f0': 700, 'f1': 700, 'sustain': 0.8, 'decay': 0.05, 'lpf': (380, 380), 'gain': 1.4},
    ], {'loop': True}),
    # BGM(게임플레이 트랙, C 루트)과 조화되도록 피격음을 C키 음정으로 튜닝 —
    # 거친 스퀘어/톱니 대신 트라이앵글·사인 계열로 음악에 녹아들게 한다.
    # enemy_hit: G4→G3(5도음) 짧은 플럭 + 약한 타격 노이즈
    ('enemy_hit', [
        {'wave': 'tri', 'f0': 392, 'f1': 196, 'decay': 0.1, 'curve': 2.0},
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'decay': 0.05, 'lpf': (2500, 800),
         'curve': 2.0, 'gain': 0.35},
    ], None),
    # player_hurt: C4→C3 하강(루트음) + C3→C2 사인 서브로 무게감, 약한 비브라토로 "아픔" 표현
    ('player_hurt', [
        {'wave': 'tri', 'f0': 261.6, 'f1': 130.8, 'decay': 0.25, 'vib': (6, 22),
         'lpf': (2500, 900), 'curve': 1.5},
        {'wave': 'sine', 'f0': 130.8, 'f1': 65.4, 'decay': 0.2, 'curve': 2.0, 'gain': 0.7},
    ], None),
    # 재장전 "철-컥" (둔탁 버전): 고역 클릭 대신 저역 중심의 묵직한 이중 타격.
    # 음정은 BGM(C 루트)에 맞춘 G(5도) 계열, 저역 사인이 무게를 받친다.
    ('reload', [
        # "철": 당김 — 둔한 중저역 클릭 + G4→G3 짧은 톤
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'decay': 0.05, 'lpf': (1800, 500),
         'curve': 3.0, 'gain': 1.1},
        {'wave': 'tri', 'f0': 392, 'f1': 196, 'decay': 0.05, 'curve': 3.0, 'gain': 0.5},
        {'wave': 'sine', 'f0': 147, 'f1': 98, 'decay': 0.06, 'curve': 2.0, 'gain': 0.6},
        # "컥": 복귀 — 더 묵직한 저역 클랙 + G3→G2 톤 + G2→G1 서브 바디
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'delay': 0.1, 'decay': 0.08,
         'lpf': (1400, 300), 'curve': 3.0, 'gain': 1.4},
        {'wave': 'tri', 'f0': 196, 'f1': 98, 'delay': 0.1, 'decay': 0.08,
         'curve': 3.0, 'gain': 0.7},
        {'wave': 'sine', 'f0': 98, 'f1': 49, 'delay': 0.1, 'decay': 0.13,
         'curve': 2.0, 'gain': 1.0},
    ], {'drive': 2.0}),
    ('dash', [
        {'wave': 'noise', 'f0': 5000, 'f1': 5000, 'attack': 0.04, 'sustain': 0.08, 'decay': 0.12,
         'lpf': (900, 5200), 'hpf': 350},
    ], None),
    # 카드를 테이블에 내려놓는 느낌: 저역 "툭" + 종이 스치는 짧은 노이즈, 존재감 낮게
    ('card_use', [
        {'wave': 'sine', 'f0': 190, 'f1': 65, 'decay': 0.09, 'curve': 2.0},
        {'wave': 'noise', 'f0': 22050, 'f1': 22050, 'attack': 0.01, 'decay': 0.11,
         'lpf': (1400, 350), 'curve': 2.0, 'gain': 0.3},
    ], None),
    ('pickup', [
        {'wave': 'square', 'f0': 990, 'f1': 990, 'duty': 0.5, 'sustain': 0.06, 'decay': 0.18,
         'arp': (0.07, 1.335)},
    ], None),
    ('door_open', [
        {'wave': 'noise', 'f0': 900, 'f1': 300, 'attack': 0.05, 'sustain': 0.25, 'decay': 0.3,
         'lpf': (320, 130), 'gain': 1.3},
        {'wave': 'saw', 'f0': 72, 'f1': 46, 'sustain': 0.25, 'decay': 0.3, 'lpf': (250, 120), 'gain': 0.5},
    ], None),
    ('explosion', [
        {'wave': 'noise', 'f0': 4000, 'f1': 600, 'attack': 0.005, 'sustain': 0.1, 'decay': 0.6,
         'lpf': (3200, 220), 'gain': 1.2},
        {'wave': 'sine', 'f0': 95, 'f1': 38, 'decay': 0.5, 'gain': 0.9},
    ], None),
    ('ui_click', [
        {'wave': 'square', 'f0': 1150, 'f1': 900, 'duty': 0.3, 'sustain': 0.015, 'decay': 0.045, 'gain': 0.7},
    ], None),
]

repo_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(repo_root, 'Assets', 'Audio', 'SFX')
os.makedirs(out_dir, exist_ok=True)

for name, layers, opts in SOUNDS:
    opts = opts or {}
    rng = random.Random(name)  # deterministic per sound
    samples = mix(layers, rng)
    drive = opts.get('drive')
    if drive:
        samples = [math.tanh(s * drive) for s in samples]
    samples = normalize(samples)
    if opts.get('loop'):
        samples = make_loopable(samples)
    else:
        samples = declick(samples)
    write_wav(os.path.join(out_dir, name + '.wav'), samples)
    print('%-20s %5.2fs' % (name + '.wav', len(samples) / SR))
print('done')
