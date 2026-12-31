"use client";

import { useRef, useState } from "react";

export default function BugSoundButton({ assetVersion, soundId, name }: {
  assetVersion: string;
  soundId: string;
  name: string;
}) {
  const audio = useRef<HTMLAudioElement | null>(null);
  const [playing, setPlaying] = useState(false);
  const [error, setError] = useState(false);
  const url = `/assets/${encodeURIComponent(assetVersion)}/sounds/${encodeURIComponent(soundId)}.mp3`;

  async function toggle() {
    if (!audio.current) return;
    if (playing) {
      audio.current.pause();
      audio.current.currentTime = 0;
      setPlaying(false);
      return;
    }
    setError(false);
    try {
      await audio.current.play();
      setPlaying(true);
    } catch {
      setError(true);
    }
  }

  return (
    <div>
      <audio ref={audio} src={url} preload="none" onEnded={() => setPlaying(false)} onError={() => { setPlaying(false); setError(true); }} />
      <button type="button" className="text-link" onClick={toggle}>
        {playing ? `停止${name}的聲音` : `播放${name}的聲音`}
      </button>
      {error && <p className="page-note" role="status">這個音虫的聲音尚未提供。</p>}
    </div>
  );
}
