package main

import (
	"encoding/json"
	"log"
	"net/http"
	"os"
	"path/filepath"
	"sync"
	"time"

	"leidian3/server/internal/ad"
	"leidian3/server/internal/battle"
	"leidian3/server/internal/cfg"
	"leidian3/server/internal/forge"
	"leidian3/server/internal/gm"
	"leidian3/server/internal/middleware"
	"leidian3/server/internal/patrol"
	"leidian3/server/internal/pay"
	"leidian3/server/internal/player"
	"leidian3/server/internal/rank"
	"leidian3/server/internal/shop"
)

type apiResp struct {
	Code    int    `json:"code"`
	Message string `json:"message"`
	Data    any    `json:"data,omitempty"`
}

func writeJSON(w http.ResponseWriter, status int, code int, msg string, data any) {
	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(status)
	_ = json.NewEncoder(w).Encode(apiResp{Code: code, Message: msg, Data: data})
}

func main() {
	dataDir := os.Getenv("LEIDIAN_CFG_DIR")
	if dataDir == "" {
		dataDir = filepath.Join("internal", "cfg", "data")
	}
	tables, err := cfg.LoadAll(dataDir)
	if err != nil {
		log.Fatalf("failed to load config tables from %s: %v", dataDir, err)
	}

	var (
		mu       sync.Mutex
		nextBid  int64 = 1
		sessions       = make(map[int64]*battle.Session)
	)

	idem := middleware.NewIdempotencyStore()
	patrolSvc := patrol.NewService()
	endlessLadder := rank.NewLadder(1)
	shopSvc := shop.NewService()
	paySecret := os.Getenv("LEIDIAN_WX_PAY_SECRET")
	if paySecret == "" {
		paySecret = "dev_wx_pay_secret"
	}
	paySvc := pay.NewService(paySecret)
	adSvc := ad.NewService()
	gmSvc := gm.NewService()
	mux := http.NewServeMux()

	mux.HandleFunc("/health", func(w http.ResponseWriter, r *http.Request) {
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"service": "leidian3-api", "time": time.Now().Unix()})
	})

	// POST /api/v1/auth/wxlogin
	mux.HandleFunc("/api/v1/auth/wxlogin", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			Code string `json:"code"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil || req.Code == "" {
			writeJSON(w, http.StatusBadRequest, 4001, "missing wx login code", nil)
			return
		}
		// Production: call WeChat jscode2session API & issue signed JWT
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{
			"token":    "dev_jwt_" + req.Code,
			"playerId": 10001,
			"level":    1,
		})
	})

	// POST /api/v1/battle/start
	mux.HandleFunc("/api/v1/battle/start", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerID int64   `json:"playerId"`
			StageID  int     `json:"stageId"`
			MaxDPS   float64 `json:"maxDps"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil || req.StageID <= 0 {
			writeJSON(w, http.StatusBadRequest, 4002, "invalid battle start payload", nil)
			return
		}
		mu.Lock()
		bid := nextBid
		nextBid++
		sess := &battle.Session{
			BattleID:       bid,
			PlayerID:       req.PlayerID,
			StageID:        req.StageID,
			Seed:           battle.GenerateSeed(),
			PlayerMaxDPS:   req.MaxDPS,
			MinDurationSec: 8.0,
			StartedAt:      time.Now(),
		}
		sessions[bid] = sess
		mu.Unlock()
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"battleId": bid, "seed": sess.Seed})
	})

	// POST /api/v1/battle/settle
	mux.HandleFunc("/api/v1/battle/settle", func(w http.ResponseWriter, r *http.Request) {
		var req battle.SettleRequest
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4003, "invalid settle payload", nil)
			return
		}
		mu.Lock()
		sess := sessions[req.BattleID]
		err := battle.ValidateSettlement(sess, req)
		if err == nil {
			sess.Settled = true
		}
		mu.Unlock()
		if err != nil {
			writeJSON(w, http.StatusUnprocessableEntity, 4221, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{
			"accepted":   true,
			"rewardGold": 150 * sess.StageID,
		})
	})

	// POST /api/v1/forge/enhance
	mux.HandleFunc("/api/v1/forge/enhance", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerLevel int               `json:"playerLevel"`
			Equip       forge.EquipRecord `json:"equip"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4004, "invalid enhance payload", nil)
			return
		}
		quote, err := forge.QuoteEnhance(tables, req.PlayerLevel, req.Equip)
		if err != nil {
			writeJSON(w, http.StatusForbidden, 4031, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", quote)
	})

	// POST /api/v1/player/power
	mux.HandleFunc("/api/v1/player/power", func(w http.ResponseWriter, r *http.Request) {
		var snap player.StatSnapshot
		if err := json.NewDecoder(r.Body).Decode(&snap); err != nil {
			writeJSON(w, http.StatusBadRequest, 4005, "invalid stat snapshot", nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"power": player.ComputePower(snap, tables.Global)})
	})

	// POST /api/v1/patrol/start
	mux.HandleFunc("/api/v1/patrol/start", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerID         int64 `json:"playerId"`
			ClearedLevel     int   `json:"clearedLevel"`
			StageID          int   `json:"stageId"`
			RecommendedPower int   `json:"recommendedPower"`
			PlayerPower      int   `json:"playerPower"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4006, "invalid patrol start payload", nil)
			return
		}
		sess, err := patrolSvc.Start(req.PlayerID, req.ClearedLevel, req.StageID, req.RecommendedPower, req.PlayerPower, time.Now())
		if err != nil {
			writeJSON(w, http.StatusForbidden, 4032, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", sess)
	})

	// POST /api/v1/patrol/claim
	mux.HandleFunc("/api/v1/patrol/claim", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerID int64 `json:"playerId"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4007, "invalid patrol claim payload", nil)
			return
		}
		rew, err := patrolSvc.Claim(req.PlayerID, time.Now())
		if err != nil {
			writeJSON(w, http.StatusForbidden, 4033, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", rew)
	})

	// POST /api/v1/rank/endless/submit
	mux.HandleFunc("/api/v1/rank/endless/submit", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerLevel int        `json:"playerLevel"`
			Entry       rank.Entry `json:"entry"`
			MaxDPS      float64    `json:"maxDps"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4008, "invalid endless submit payload", nil)
			return
		}
		if err := endlessLadder.Submit(req.PlayerLevel, req.Entry, req.MaxDPS); err != nil {
			writeJSON(w, http.StatusUnprocessableEntity, 4222, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"season": endlessLadder.Season, "accepted": true})
	})

	// GET /api/v1/rank/endless/top
	mux.HandleFunc("/api/v1/rank/endless/top", func(w http.ResponseWriter, r *http.Request) {
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{
			"season":  endlessLadder.Season,
			"entries": endlessLadder.TopN(50),
		})
	})

	// POST /api/v1/shop/buy
	mux.HandleFunc("/api/v1/shop/buy", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerID int64  `json:"playerId"`
			OfferID  string `json:"offerId"`
			Balance  int64  `json:"balance"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4009, "invalid shop buy payload", nil)
			return
		}
		offer, left, err := shopSvc.Buy(req.PlayerID, req.OfferID, req.Balance, time.Now())
		if err != nil {
			writeJSON(w, http.StatusForbidden, 4034, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"offer": offer, "balanceLeft": left})
	})

	// POST /api/v1/pay/wx_callback
	mux.HandleFunc("/api/v1/pay/wx_callback", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			OrderID   string `json:"orderId"`
			Payload   string `json:"payload"`
			Signature string `json:"signature"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4010, "invalid pay callback", nil)
			return
		}
		delivered, diamonds, err := paySvc.HandleCallback(req.OrderID, req.Payload, req.Signature)
		if err != nil {
			writeJSON(w, http.StatusUnauthorized, 4011, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"deliveredNow": delivered, "diamonds": diamonds})
	})

	// POST /api/v1/ad/reward
	mux.HandleFunc("/api/v1/ad/reward", func(w http.ResponseWriter, r *http.Request) {
		var req struct {
			PlayerID  int64  `json:"playerId"`
			Placement string `json:"placement"`
			IsEnded   bool   `json:"isEnded"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4012, "invalid ad payload", nil)
			return
		}
		remaining, err := adSvc.ClaimReward(req.PlayerID, req.Placement, req.IsEnded, time.Now())
		if err != nil {
			writeJSON(w, http.StatusForbidden, 4035, err.Error(), nil)
			return
		}
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"granted": true, "remainingToday": remaining})
	})

	// GET/POST /api/v1/gm/notice
	mux.HandleFunc("/api/v1/gm/notice", func(w http.ResponseWriter, r *http.Request) {
		if r.Method == http.MethodGet {
			writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"notice": gmSvc.GetAnnouncement()})
			return
		}
		var req struct {
			Operator string `json:"operator"`
			Notice   string `json:"notice"`
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeJSON(w, http.StatusBadRequest, 4013, "invalid gm payload", nil)
			return
		}
		gmSvc.SetAnnouncement(req.Operator, req.Notice)
		writeJSON(w, http.StatusOK, 0, "ok", map[string]any{"notice": gmSvc.GetAnnouncement(), "auditCount": len(gmSvc.AuditLogs())})
	})

	addr := os.Getenv("LEIDIAN_ADDR")
	if addr == "" {
		addr = ":8080"
	}
	log.Printf("Leidian3 API server listening on %s", addr)
	log.Fatal(http.ListenAndServe(addr, idem.Wrap(mux)))
}
