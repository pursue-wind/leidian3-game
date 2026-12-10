# 《代号·雷电》客户端 ↔ Go 服务端接口协议规范

## 1. 通用约定
- **Base URL**：`/api/v1`（线上强制 HTTPS）
- **鉴权头**：`Authorization: Bearer <jwt>`
- **幂等头（所有写请求必填）**：`X-Req-Id: <32位UUID>`。服务端通过 `IdempotencyStore` + `op_log(req_id UNIQUE)` 保证弱网重试不重复扣费、不重复发奖。
- **统一响应包体**：
  ```json
  { "code": 0, "message": "ok", "data": { ... } }
  ```

## 2. 接口清单

| 方法 | 路径 | 职责 | 关键校验点 |
|---|---|---|---|
| `GET` | `/health` | 健康检查 | 探活与服务器时间 |
| `POST` | `/api/v1/auth/wxlogin` | 微信 `code2session` 登录换 JWT | 签发 JWT 与玩家基础档案 |
| `POST` | `/api/v1/player/power` | 战力校验接口 | 与客户端 `PowerCalculator.cs` 结果逐字节一致 |
| `POST` | `/api/v1/battle/start` | 开战申请 | 下发确定性随机 `seed` 与 `battleId` |
| `POST` | `/api/v1/battle/settle` | 战斗结算 | 反作弊：拒绝 0 秒通关与超过理论最大 DPS 上限 |
| `POST` | `/api/v1/forge/enhance` | 维修车间强化报价/执行 | Lv.10 解锁、残缺拒绝、传说/神话材料 ×2、乐观锁 |
| `POST` | `/api/v1/patrol/start` | 开启离线巡逻 | 仅限已通关关卡，按战力缩减耗时（下限 300s） |
| `POST` | `/api/v1/patrol/claim` | 领取巡逻收益 | 严格按服务端时钟校验，防改客户端时间与重领 |
| `POST` | `/api/v1/rank/endless/submit` | 无尽模式提交成绩 | Lv.80 解锁 + DPS×时间反作弊 |
| `GET` | `/api/v1/rank/endless/top` | 获取无尽全服天梯 Top50 | 赛季制排行 |
| `POST` | `/api/v1/shop/buy` | 商店购买 | 服务端 CST 跨日限购重置 |
| `POST` | `/api/v1/pay/wx_callback` | 微信虚拟支付回调 | HMAC-SHA256 验签 + 幂等发货 + 定时掉单补发 |
| `POST` | `/api/v1/ad/reward` | 激励视频广告发奖 | 仅 `isEnded=true` 发奖 + 分场景每日上限 |
| `GET/POST` | `/api/v1/gm/notice` | 热更公告与 GM 审计 | 写操作强制记录 `AuditEntry` |

## 3. 微信开放数据域消息协议（`openDataContext/index.js`）
- 上报战力：`wx.setUserCloudStorage({ KVDataList: [{ key: "power", value: "<int>" }] })`（战力变化且节流 ≥ 10 秒上报）
- 拉取好友排行：`openDataContext.postMessage({ type: "FETCH_FRIEND_POWER_RANK" })`
- 列表滚动：`openDataContext.postMessage({ type: "SCROLL_RANK", scrollY: 120 })`
