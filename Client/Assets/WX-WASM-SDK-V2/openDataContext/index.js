// WeChat MiniGame OpenDataContext: Friend Power Ranking (F9.7)
// Renders friend leaderboard sorted descending by cloud storage key 'power'.

const sharedCanvas = wx.getSharedCanvas();
const ctx = sharedCanvas.getContext('2d');

let cachedFriends = [];

function parsePower(kvList) {
  if (!Array.isArray(kvList)) return 0;
  for (let i = 0; i < kvList.length; i++) {
    if (kvList[i].key === 'power') {
      const n = parseInt(kvList[i].value, 10);
      return Number.isFinite(n) ? n : 0;
    }
  }
  return 0;
}

function renderList(list, scrollY) {
  const w = sharedCanvas.width;
  const h = sharedCanvas.height;
  ctx.clearRect(0, 0, w, h);

  ctx.fillStyle = 'rgba(12, 18, 32, 0.92)';
  ctx.fillRect(0, 0, w, h);

  ctx.fillStyle = '#E8F2FF';
  ctx.font = 'bold 28px sans-serif';
  ctx.fillText('好友战力排行', 24, 46);

  const rowH = 72;
  const startY = 72 - (scrollY || 0);
  for (let i = 0; i < list.length; i++) {
    const y = startY + i * rowH;
    if (y + rowH < 64 || y > h) continue;

    ctx.fillStyle = i % 2 === 0 ? 'rgba(30, 44, 72, 0.7)' : 'rgba(22, 33, 56, 0.7)';
    ctx.fillRect(16, y, w - 32, rowH - 8);

    ctx.fillStyle = i < 3 ? '#FFD166' : '#A9C0E0';
    ctx.font = 'bold 24px sans-serif';
    ctx.fillText('#' + (i + 1), 28, y + 40);

    ctx.fillStyle = '#FFFFFF';
    ctx.font = '22px sans-serif';
    ctx.fillText(String(list[i].nickname || '飞行员').slice(0, 12), 96, y + 40);

    ctx.fillStyle = '#4CC9F0';
    ctx.font = 'bold 24px sans-serif';
    ctx.textAlign = 'right';
    ctx.fillText('战力 ' + list[i].power, w - 32, y + 40);
    ctx.textAlign = 'left';
  }
}

wx.onMessage((msg) => {
  if (!msg || !msg.type) return;
  if (msg.type === 'FETCH_FRIEND_POWER_RANK') {
    wx.getFriendCloudStorage({
      keyList: ['power'],
      success: (res) => {
        cachedFriends = (res.data || [])
          .map((u) => ({
            nickname: u.nickname,
            avatarUrl: u.avatarUrl,
            power: parsePower(u.KVDataList),
          }))
          .sort((a, b) => b.power - a.power);
        renderList(cachedFriends, 0);
      },
      fail: () => {
        renderList([], 0);
      },
    });
  } else if (msg.type === 'SCROLL_RANK') {
    renderList(cachedFriends, msg.scrollY || 0);
  }
});
