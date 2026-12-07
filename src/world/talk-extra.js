// 村民說話的內容（talk.js 的 extra）：這個人現在會講的傳聞、誰讓據點沒有怪物、剛收到小委託的謝詞。
// 從 game.js 抽出來，免得那裡超過 300 行；每次說話才算一次，不進存檔。
export function createTalkExtra({ news, chronicle, log }) {
  return (npc) => {
    // 謝詞看最後一筆紀錄：剛好在收件人面前結清村民小委託時，他那句話要多謝一聲
    const last = log.all().at(-1);
    return {
      news: news(npc.settle, npc.id),
      clearedBy: (nestId) => chronicle.clearedBy(nestId),
      thanks: last?.verb === 'questclaim' && last.data.kind === 'errand' && last.data.target === npc.id,
    };
  };
}
