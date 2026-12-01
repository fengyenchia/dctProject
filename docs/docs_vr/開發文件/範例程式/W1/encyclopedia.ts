export const encyclopedia = [
  ['A1', '海天使 1', '鬧鐘'],
  ['A2', '海天使 2', '廣播壞掉'],
  ['A3', '海天使 3', '警報'],
  ['A4', '海天使 4', '戶外活動聲'],
  ['B1', '海蛞蝓 1', '電視雜訊'],
  ['B2', '海蛞蝓 2', '飆仔／喇叭聲'],
  ['B3', '海蛞蝓 3', '玩具'],
  ['B4', '海蛞蝓 4', '冷氣'],
  ['C1', '魟魚', '下雨'],
].map(([variant_id, name, source_label]) => ({ variant_id, image_id: variant_id, name, source_label }));
