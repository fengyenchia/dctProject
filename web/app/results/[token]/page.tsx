import { loadResult } from "@/lib/api/results/server";
import ResultIcon from "@/components/common/ResultIcon";
import Link from "next/link";
import { encyclopedia } from "@/lib/api/results/encyclopedia";
import BugSoundButton from "@/components/results/BugSoundButton";

export const dynamic = 'force-dynamic';
export const metadata = { title: 'Result' };

export default async function ResultPage({
  params,
}: {
  params: Promise<{ token: string }>;
}) {
  const { token } = await params;
  const result = await loadResult(token);
  if (!result)
    return (
      <main className="page-shell page-shell-narrow">
        <h1 className="title">成果尚未就緒或連結無效</h1>
        <p className="page-description">請稍後重新整理。</p>
        <Link className="text-link" href="/results">看看其他人的成果</Link>
      </main>
    );
  const count = result.variants.length;
  const collected = new Map(result.variants.map(item => [item.variant_id, item]));
  const legacy = result.variants.filter(item => !encyclopedia.some(entry => entry.variant_id === item.variant_id));
  // 暫用文案，正式版與 VR 的兩版感謝信共用企劃交付內容。
  const letter = count <= 2
    ? "謝謝你走進這座城市，聽見街道上的聲音。"
    : "這些聲音讓更多街角得以修復。謝謝你一路探索。";

  const assetVersion = result.asset_version;

  function renderEntry(item: (typeof encyclopedia)[number], captured: boolean, soundId?: string) {
    const iconUrl = `/assets/${encodeURIComponent(assetVersion)}/images/${encodeURIComponent(item.image_id)}.png`;
    return (
      <li className="content-panel" key={item.variant_id}>
        <div className={captured ? undefined : "saturate-[.2] opacity-60"}>
          <ResultIcon url={iconUrl} name={item.name} code={item.variant_id} />
        </div>
        <h2>{item.name}</h2>
        <p className="page-note">{item.source_label} · {captured ? "已收集" : "未收集"}</p>
        {captured && soundId && <BugSoundButton assetVersion={assetVersion} soundId={soundId} name={item.name} />}
      </li>
    );
  }
  return (
    <main className="page-shell page-shell-narrow">
      <h1 className="title">{result.result_id} 的成果</h1>
      <p className="page-description">{letter}</p>
      <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3" aria-label="音虫圖鑑">
        {encyclopedia.map(entry => {
          const match = collected.get(entry.variant_id);
          return renderEntry(match ?? entry, match !== undefined, match?.sound_id);
        })}
      </ul>
      {legacy.length > 0 && (
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3" aria-label="舊版收藏">
          {legacy.map(item => renderEntry(item, true, item.sound_id))}
        </ul>
      )}
      <p className="page-note">
        本場共收藏 {count} 個變體，已完成城市修復。請保存此連結；服務保留期間依團隊公告。
      </p>
    </main>
  );
}
