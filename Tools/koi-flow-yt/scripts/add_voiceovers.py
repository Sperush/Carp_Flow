import argparse
import asyncio
import os
import re
import subprocess
import tempfile
import wave
import edge_tts
import imageio_ffmpeg
import numpy as np
from scipy import signal

ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt"
OUTPUTS = os.path.join(ROOT, "outputs")
VOICED_DIR = os.path.join(OUTPUTS, "Voiced")
SR = 48000

VOICES = {
    "US": {"Female": "en-US-EmmaNeural", "Male": "en-US-AndrewNeural"},
    "JP": {"Female": "ja-JP-NanamiNeural", "Male": "ja-JP-KeitaNeural"},
    "KR": {"Female": "ko-KR-SunHiNeural", "Male": "ko-KR-InJoonNeural"},
    "TW": {"Female": "zh-TW-HsiaoChenNeural", "Male": "zh-CN-YunxiNeural"},
}

SCRIPTS = {
    "lv10": {
        "US": [
            (0.3, "+4%", "+0Hz", "Super Hard Level 10! Almost nobody beats this pond on their first try."),
            (9.1, "+5%", "+1Hz", "Watch out! The dragon gate just reversed—clear those cloud traps fast!"),
            (16.4, "+6%", "+2Hz", "Whoa, eighteen combo! Everything is flowing so smooth!"),
            (22.7, "+7%", "+2Hz", "Wait—the pond froze solid! Swipe to shatter the ice before it jams!"),
            (28.6, "+12%", "+4Hz", "Oh no! Twelve out of twelve, it's full!"),
            (31.1, "+6%", "+1Hz", "Ninety-nine percent fail here. Think you can beat it?"),
        ],
        "JP": [
            (0.3, "+4%", "+0Hz", "超激ムズのレベル10！初見クリアはほぼ無理かも。"),
            (9.1, "+5%", "+1Hz", "気をつけて！門が逆回転したよ、雲のワナも急いで消して！"),
            (16.4, "+6%", "+2Hz", "すごい、18コンボ！めちゃくちゃ気持ちよく流れてる！"),
            (22.7, "+7%", "+2Hz", "えっ、池が凍っちゃった！スワイプして氷を砕いて！"),
            (28.6, "+12%", "+4Hz", "やばい！12匹で満タンだ！"),
            (31.1, "+14%", "+1Hz", "99%が失敗！勝てるかな？"),
        ],
        "KR": [
            (0.3, "+4%", "+0Hz", "극악 난이도 레벨 10! 한 번에 깨는 사람이 거의 없어요."),
            (9.1, "+5%", "+1Hz", "조심해요! 신전 문이 거꾸로 돌고 있어요, 구름 함정도 빨리 치워야 해요!"),
            (16.4, "+6%", "+2Hz", "우와, 18콤보! 진짜 시원하게 잘 풀리는데요!"),
            (22.7, "+7%", "+2Hz", "어, 연못이 꽁꽁 얼었어요! 빨리 문질러서 얼음을 깨야 해요!"),
            (28.6, "+12%", "+4Hz", "큰일났다! 12마리 꽉 찼어요!"),
            (31.1, "+8%", "+1Hz", "99% 실패! 도전할래요?"),
        ],
        "TW": [
            (0.3, "+4%", "+0Hz", "地獄級第10關！幾乎沒人第一次就能過關。"),
            (9.1, "+5%", "+1Hz", "小心！傳送門反轉了，趕快清掉那些雲朵陷阱！"),
            (16.4, "+6%", "+2Hz", "哇，18連擊！這波節奏流暢得超舒服！"),
            (22.7, "+7%", "+2Hz", "等等，魚池突然結冰了！快滑動水面把冰塊敲碎！"),
            (28.6, "+12%", "+4Hz", "糟了！12隻滿池爆滿啦！"),
            (31.1, "+8%", "+1Hz", "99%都失敗！換你挑戰！"),
        ],
    },
    "dragon": {
        "US": [
            (0.3, "+4%", "+0Hz", "Don't fill the icy pond! One wrong koi and the whole loop jams."),
            (9.2, "+5%", "+1Hz", "Match the right colors and watch the combo explode past thirty!"),
            (21.8, "+10%", "+4Hz", "Whoa, thirteen out of thirteen! The pond is about to burst!"),
            (25.5, "+7%", "+3Hz", "Insane fifty-nine combo! What an unbelievable comeback!"),
        ],
        "JP": [
            (0.3, "+4%", "+0Hz", "凍える池をあふれさせるな！順番を間違えるとすぐ詰まっちゃうよ。"),
            (9.2, "+5%", "+1Hz", "色を見極めて流し込もう！あっという間に30コンボ突破！"),
            (21.7, "+12%", "+4Hz", "うわ、13匹で限界！大ピンチ！"),
            (25.5, "+7%", "+3Hz", "すごすぎる、59コンボで大逆転！最高にスッキリなクリア！"),
        ],
        "KR": [
            (0.3, "+4%", "+0Hz", "얼음 연못을 채우지 마세요! 순서가 꼬이면 바로 막혀 버려요."),
            (9.2, "+5%", "+1Hz", "색깔을 잘 맞춰서 보내 보세요! 순식간에 30콤보 돌파!"),
            (21.8, "+10%", "+4Hz", "어어, 13마리 한계! 연못이 넘치기 직전이에요!"),
            (25.5, "+7%", "+3Hz", "미쳤다, 59콤보 대역전! 진짜 속 시원한 완벽 클리어!"),
        ],
        "TW": [
            (0.3, "+4%", "+0Hz", "千萬別讓冰凍魚池爆滿！點錯一隻整圈就會卡死。"),
            (9.2, "+5%", "+1Hz", "看準顏色順序送進門，連擊瞬間衝破30次！"),
            (21.8, "+10%", "+4Hz", "哇，13隻滿池千鈞一髮！魚池快要炸開啦！"),
            (25.5, "+7%", "+3Hz", "太扯了，59連擊極限翻盤！這波清場真的超紓壓！"),
        ],
    },
    "home": {
        "US": [
            (0.3, "+0%", "+0Hz", "Welcome to your cozy winter koi sanctuary."),
            (4.1, "+2%", "+1Hz", "Tap the pond to feed your koi and watch them grow!"),
            (12.5, "+4%", "+2Hz", "Open your collection and upgrade your favorite koi!"),
            (16.3, "+3%", "+2Hz", "Level five max! Which koi is your favorite?"),
        ],
        "JP": [
            (0.3, "+0%", "+0Hz", "雪景色の癒やし錦鯉の池へようこそ。"),
            (4.1, "+2%", "+1Hz", "池をタップしてエサをあげると、ぐんぐん育つよ！"),
            (12.5, "+4%", "+2Hz", "コレクションを開いて、お気に入りの錦鯉を強化しよう！"),
            (16.3, "+3%", "+2Hz", "レベル5マックス！あなたの推し鯉はどれ？"),
        ],
        "KR": [
            (0.3, "+0%", "+0Hz", "겨울 감성 가득한 나만의 비단잉어 연못이에요."),
            (4.1, "+2%", "+1Hz", "연못을 터치해 먹이를 주면 쑥쑥 자라나요!"),
            (12.5, "+4%", "+2Hz", "컬렉션을 열어 마음에 드는 비단잉어를 강화해 보세요!"),
            (16.3, "+3%", "+2Hz", "레벨 5 맥스 달성! 어떤 비단잉어가 제일 예뻐요?"),
        ],
        "TW": [
            (0.3, "+0%", "+0Hz", "歡迎來到超療癒的冬日錦鯉魚池。"),
            (4.1, "+2%", "+1Hz", "輕點水面餵魚，看著錦鯉一步步長大！"),
            (12.5, "+4%", "+2Hz", "打開魚池圖鑑，把最喜歡的錦鯉升到滿級！"),
            (16.3, "+3%", "+2Hz", "衝到滿級5等！你最喜歡哪一隻錦鯉呢？"),
        ],
    },
}

JOBS = [
    ("US", "lv10",   os.path.join(OUTPUTS, "EP01_Lv10_ASO_V2_AnimatedMascot.mp4"),     "US01_Lv10_FailBait"),
    ("US", "dragon", os.path.join(OUTPUTS, "EP01_DontFillPond_MascotDragon_V2.mp4"),   "US02_DontFillPond_Dragon"),
    ("US", "home",   os.path.join(OUTPUTS, "Creative_HomeFeed_MascotCyanKoi.mp4"),     "US03_HomeFeed_CyanKoi"),
    ("JP", "lv10",   os.path.join(OUTPUTS, "Localized", "JP", "JP01_Lv10_FailBait.mp4"),       "JP01_Lv10_FailBait"),
    ("JP", "dragon", os.path.join(OUTPUTS, "Localized", "JP", "JP02_DontFillPond_Dragon.mp4"), "JP02_DontFillPond_Dragon"),
    ("JP", "home",   os.path.join(OUTPUTS, "Localized", "JP", "JP03_HomeFeed_CyanKoi.mp4"),    "JP03_HomeFeed_CyanKoi"),
    ("KR", "lv10",   os.path.join(OUTPUTS, "Localized", "KR", "KR01_Lv10_FailBait.mp4"),       "KR01_Lv10_FailBait"),
    ("KR", "dragon", os.path.join(OUTPUTS, "Localized", "KR", "KR02_DontFillPond_Dragon.mp4"), "KR02_DontFillPond_Dragon"),
    ("KR", "home",   os.path.join(OUTPUTS, "Localized", "KR", "KR03_HomeFeed_CyanKoi.mp4"),    "KR03_HomeFeed_CyanKoi"),
    ("TW", "lv10",   os.path.join(OUTPUTS, "Localized", "TW", "TW01_Lv10_FailBait.mp4"),       "TW01_Lv10_FailBait"),
    ("TW", "dragon", os.path.join(OUTPUTS, "Localized", "TW", "TW02_DontFillPond_Dragon.mp4"), "TW02_DontFillPond_Dragon"),
    ("TW", "home",   os.path.join(OUTPUTS, "Localized", "TW", "TW03_HomeFeed_CyanKoi.mp4"),    "TW03_HomeFeed_CyanKoi"),
]

SOS_HP = signal.butter(2, 85.0, btype="highpass", fs=SR, output="sos")


def decode_audio_pcm(ffmpeg, media_path, channels=2, atempo=None):
    cmd = [ffmpeg, "-hide_banner", "-loglevel", "error", "-i", media_path]
    if atempo is not None and abs(atempo - 1.0) > 0.01:
        cmd += ["-af", f"atempo={atempo:.4f}"]
    cmd += ["-f", "f32le", "-acodec", "pcm_f32le", "-ac", str(channels), "-ar", str(SR), "pipe:1"]
    res = subprocess.run(cmd, capture_output=True)
    if res.returncode != 0:
        raise RuntimeError(f"ffmpeg decode failed for {media_path}: {res.stderr.decode('utf-8', 'replace')}")
    arr = np.frombuffer(res.stdout, dtype=np.float32)
    if channels == 2:
        n = (len(arr) // 2) * 2
        return arr[:n].reshape((-1, 2)).copy()
    return arr.copy()


def trim_silence(mono, thresh=0.008, pad_ms=25):
    idx = np.where(np.abs(mono) > thresh)[0]
    if len(idx) == 0:
        return mono
    pad = int(SR * pad_ms / 1000)
    s = max(0, int(idx[0]) - pad)
    e = min(len(mono), int(idx[-1]) + pad)
    return mono[s:e]


def normalize_voice(mono, target_dbfs=-15.0, peak_cap=0.85):
    if len(mono) == 0:
        return mono
    if len(mono) > 64:
        mono = signal.sosfiltfilt(SOS_HP, mono).astype(np.float32)
    rms = float(np.sqrt(np.mean(mono ** 2)) + 1e-9)
    target_rms = 10.0 ** (target_dbfs / 20.0)
    gain = target_rms / rms
    out = mono * gain
    peak = float(np.max(np.abs(out)) + 1e-9)
    if peak > peak_cap:
        out = out * (peak_cap / peak)
    # 12ms fade in/out for zero clicks
    fade = min(int(SR * 0.012), len(out) // 4)
    if fade > 0:
        out[:fade] *= np.linspace(0.0, 1.0, fade, dtype=np.float32)
        out[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
    return out


def compute_duck_envelope(voice_mono, duck_level=0.34, attack_ms=110, release_ms=260):
    active = (np.abs(voice_mono) > 0.014).astype(np.float32)
    # Dilate slightly via max-like box blur to cover brief syllable gaps
    win_hold = int(SR * 0.14)
    kernel_hold = np.ones(win_hold, dtype=np.float32)
    held = (np.convolve(active, kernel_hold, mode="same") > 0.5).astype(np.float32)

    # Smooth asymmetric attack/release in blocks of 256 samples for speed
    block = 256
    n = len(held)
    nb = (n + block - 1) // block
    padded = np.pad(held, (0, nb * block - n))
    block_vals = padded.reshape((nb, block)).max(axis=1)

    att_coeff = np.exp(-block / max(1.0, SR * attack_ms / 1000.0))
    rel_coeff = np.exp(-block / max(1.0, SR * release_ms / 1000.0))

    env_b = np.zeros(nb, dtype=np.float32)
    cur = 0.0
    for i in range(nb):
        tgt = float(block_vals[i])
        if tgt > cur:
            cur = att_coeff * cur + (1.0 - att_coeff) * tgt
        else:
            cur = rel_coeff * cur + (1.0 - rel_coeff) * tgt
        env_b[i] = cur

    env_full = np.repeat(env_b, block)[:n]
    return 1.0 - (1.0 - duck_level) * env_full


def soft_limit(audio, knee=0.88, ceiling=0.94):
    abs_a = np.abs(audio)
    over = abs_a > knee
    if not np.any(over):
        return audio
    out = audio.copy()
    span = ceiling - knee
    excess = (abs_a[over] - knee) / span
    limited = knee + span * np.tanh(excess)
    out[over] = np.sign(audio[over]) * limited
    return np.clip(out, -ceiling, ceiling)


def write_wav_stereo(path, stereo):
    pcm16 = np.clip(stereo * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm16.tobytes())


def measure_vol(ffmpeg, path):
    r = subprocess.run(
        [ffmpeg, "-hide_banner", "-i", path, "-af", "volumedetect", "-f", "null", "NUL"],
        capture_output=True, text=True, encoding="utf-8", errors="replace"
    )
    mean_db = max_db = None
    for line in r.stderr.splitlines():
        if "mean_volume:" in line:
            m = re.search(r"mean_volume:\s*([-\d.]+)\s*dB", line)
            if m:
                mean_db = float(m.group(1))
        if "max_volume:" in line:
            m = re.search(r"max_volume:\s*([-\d.]+)\s*dB", line)
            if m:
                max_db = float(m.group(1))
    return mean_db, max_db


async def synth_cue(text, voice, rate, pitch, out_mp3):
    candidates = [voice]
    if voice == "zh-TW-YunJheNeural":
        candidates.append("zh-CN-YunxiNeural")

    last_err = None
    for v in candidates:
        max_tries = 6 if v == voice else 3
        for attempt in range(max_tries):
            cur_pitch = pitch if attempt < 2 else "+0Hz"
            try:
                comm = edge_tts.Communicate(text=text, voice=v, rate=rate, pitch=cur_pitch)
                await comm.save(out_mp3)
                if os.path.exists(out_mp3) and os.path.getsize(out_mp3) > 500:
                    if v != voice:
                        print(f"    [fallback voice] {voice} -> {v} ({text[:16]}...)", flush=True)
                    await asyncio.sleep(0.35)
                    return
            except Exception as e:
                last_err = e
                await asyncio.sleep(1.5 * (attempt + 1))
    raise last_err


async def build_voiced_video(ffmpeg, market, script_key, src_video, out_base, gender, tmp_dir, force=False):
    voice = VOICES[market][gender]
    cues = SCRIPTS[script_key][market]
    out_dir = os.path.join(VOICED_DIR, market)
    os.makedirs(out_dir, exist_ok=True)
    out_mp4 = os.path.join(out_dir, f"{out_base}_{gender}.mp4")
    if (not force) and os.path.exists(out_mp4) and os.path.getsize(out_mp4) > 5_000_000:
        mean_db, max_db = measure_vol(ffmpeg, out_mp4)
        print(f"SKIP {market}/{out_base}_{gender}.mp4 (already exists) | mean={mean_db} dB max={max_db} dB", flush=True)
        return

    game_stereo = decode_audio_pcm(ffmpeg, src_video, channels=2)
    n_samples = len(game_stereo)
    video_dur = n_samples / SR
    voice_mono = np.zeros(n_samples, dtype=np.float32)

    placed_notes = []
    for ci, (start_sec, rate, pitch, text) in enumerate(cues):
        mp3_path = os.path.join(tmp_dir, f"{out_base}_{gender}_{ci}.mp3")
        await synth_cue(text, voice, rate, pitch, mp3_path)
        raw = decode_audio_pcm(ffmpeg, mp3_path, channels=1)
        trimmed = trim_silence(raw)

        next_start = cues[ci + 1][0] - 0.18 if ci + 1 < len(cues) else video_dur - 0.20
        max_dur = max(0.8, next_start - start_sec)
        cur_dur = len(trimmed) / SR
        tempo = 1.0
        trunc_tag = ""
        if cur_dur > max_dur:
            tempo = min(1.28, cur_dur / max(0.5, max_dur - 0.06))
            sped = decode_audio_pcm(ffmpeg, mp3_path, channels=1, atempo=tempo)
            trimmed = trim_silence(sped)
            cur_dur = len(trimmed) / SR
            if cur_dur > max_dur:
                # Truncate softly if still slightly over to prevent overlap
                if cur_dur - max_dur > 0.08:
                    trunc_tag = "[TRUNC]"
                keep = int(max_dur * SR)
                trimmed = trimmed[:keep].copy()

        normed = normalize_voice(trimmed, target_dbfs=-15.0, peak_cap=0.85)
        idx0 = int(start_sec * SR)
        idx1 = min(n_samples, idx0 + len(normed))
        if idx1 > idx0:
            voice_mono[idx0:idx1] += normed[: idx1 - idx0]
        placed_notes.append(f"c{ci+1}:{start_sec:.1f}s/{len(normed)/SR:.2f}s(x{tempo:.2f}){trunc_tag}")

    duck_env = compute_duck_envelope(voice_mono, duck_level=0.34, attack_ms=110, release_ms=260)
    voice_stereo = np.stack([voice_mono, voice_mono], axis=1)
    mixed = game_stereo * 0.88 * duck_env[:, None] + voice_stereo * 0.92
    mixed = soft_limit(mixed, knee=0.80, ceiling=0.87)

    wav_path = os.path.join(tmp_dir, f"{out_base}_{gender}.wav")
    write_wav_stereo(wav_path, mixed)

    cmd = [
        ffmpeg, "-y", "-hide_banner", "-loglevel", "error",
        "-i", src_video, "-i", wav_path,
        "-map", "0:v:0", "-map", "1:a:0",
        "-c:v", "copy",
        "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2",
        "-movflags", "+faststart",
        out_mp4
    ]
    res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if res.returncode != 0:
        raise RuntimeError(f"ffmpeg mux failed for {out_mp4}: {res.stderr}")

    mean_db, max_db = measure_vol(ffmpeg, out_mp4)
    size_mb = os.path.getsize(out_mp4) / (1024 * 1024)
    print(f"OK {market}/{out_base}_{gender}.mp4 | {size_mb:.2f} MB | mean={mean_db} dB max={max_db} dB | {' '.join(placed_notes)}", flush=True)


async def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--gender", choices=["all", "Female", "Male"], default="all")
    parser.add_argument("--force", action="store_true")
    parser.add_argument("--only", default="")
    args = parser.parse_args()

    genders = ("Female", "Male") if args.gender == "all" else (args.gender,)
    jobs = [j for j in JOBS if (not args.only) or (args.only in j[3])]
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    total = len(jobs) * len(genders)
    idx = 0
    with tempfile.TemporaryDirectory(prefix="koiflow_vo_") as tmp_dir:
        for market, script_key, src_video, out_base in jobs:
            if not os.path.exists(src_video):
                raise FileNotFoundError(f"Missing source video: {src_video}")
            for gender in genders:
                idx += 1
                print(f"[{idx}/{total}] {market} {out_base} ({gender} -> {VOICES[market][gender]}) ...", flush=True)
                await build_voiced_video(ffmpeg, market, script_key, src_video, out_base, gender, tmp_dir, force=args.force)
    print("ALL_VOICED_DONE", flush=True)


if __name__ == "__main__":
    asyncio.run(main())
