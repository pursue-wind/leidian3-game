package player_test

import (
	"path/filepath"
	"testing"
	"time"

	"leidian3/server/internal/ad"
	"leidian3/server/internal/battle"
	"leidian3/server/internal/cfg"
	"leidian3/server/internal/forge"
	"leidian3/server/internal/gm"
	"leidian3/server/internal/patrol"
	"leidian3/server/internal/pay"
	"leidian3/server/internal/player"
	"leidian3/server/internal/rank"
	"leidian3/server/internal/shop"
)

func loadTestTables(t *testing.T) *cfg.Tables {
	t.Helper()
	tables, err := cfg.LoadAll(filepath.Join("..", "cfg", "data"))
	if err != nil {
		t.Fatalf("load config failed: %v", err)
	}
	return tables
}

func TestPowerConsistencyAndMonotonicity(t *testing.T) {
	tables := loadTestTables(t)
	base := player.StatSnapshot{
		HP: 1000, Armor: 50, BaseDamage: 100, AttackSpeed: 1.0, CritRate: 0.05, CritDmg: 0.0,
	}
	p0 := player.ComputePower(base, tables.Global)
	if p0 != 392 {
		t.Fatalf("expected baseline power vector 392 (matching C# PowerCalculator), got %d", p0)
	}
	upgraded := base
	upgraded.BaseDamage = 150
	p1 := player.ComputePower(upgraded, tables.Global)
	if p1 <= p0 {
		t.Fatalf("expected power to increase monotonically: p0=%d p1=%d", p0, p1)
	}
}

func TestForgeRules(t *testing.T) {
	tables := loadTestTables(t)

	// Level 9 cannot enhance (unlocks at Lv.10)
	if _, err := forge.QuoteEnhance(tables, 9, forge.EquipRecord{Quality: forge.QualityCommon, Enhance: 0}); err != forge.ErrFeatureLocked {
		t.Fatalf("expected ErrFeatureLocked, got %v", err)
	}
	// Broken quality cannot enhance
	if _, err := forge.QuoteEnhance(tables, 20, forge.EquipRecord{Quality: forge.QualityBroken, Enhance: 0}); err != forge.ErrBrokenCannotEnhance {
		t.Fatalf("expected ErrBrokenCannotEnhance, got %v", err)
	}
	// Legendary costs 2x materials vs Common
	qCommon, err := forge.QuoteEnhance(tables, 20, forge.EquipRecord{Quality: forge.QualityCommon, Enhance: 0})
	if err != nil {
		t.Fatalf("unexpected err: %v", err)
	}
	qLeg, err := forge.QuoteEnhance(tables, 20, forge.EquipRecord{Quality: forge.QualityLegendary, Enhance: 0})
	if err != nil {
		t.Fatalf("unexpected err: %v", err)
	}
	if qLeg.Count != qCommon.Count*2 {
		t.Fatalf("expected 2x legendary cost, common=%d leg=%d", qCommon.Count, qLeg.Count)
	}
	// Mythic power cannot be copied
	if err := forge.ValidatePowerCopy(forge.EquipRecord{Quality: forge.QualityMythic}); err != forge.ErrMythicPowerUnique {
		t.Fatalf("expected ErrMythicPowerUnique, got %v", err)
	}
}

func TestBattleAntiCheat(t *testing.T) {
	sess := &battle.Session{BattleID: 1, StageID: 1, PlayerMaxDPS: 500, MinDurationSec: 8.0}
	if err := battle.ValidateSettlement(sess, battle.SettleRequest{BattleID: 1, Victory: true, DurationSec: 0.5, TotalDamageDealt: 1000}); err != battle.ErrDurationTooShort {
		t.Fatalf("expected ErrDurationTooShort, got %v", err)
	}
	if err := battle.ValidateSettlement(sess, battle.SettleRequest{BattleID: 1, Victory: true, DurationSec: 20, TotalDamageDealt: 9999999}); err != battle.ErrDamageExceedsCap {
		t.Fatalf("expected ErrDamageExceedsCap, got %v", err)
	}
	if err := battle.ValidateSettlement(sess, battle.SettleRequest{BattleID: 1, Victory: true, DurationSec: 25, TotalDamageDealt: 15000}); err != nil {
		t.Fatalf("expected valid settlement to pass, got %v", err)
	}
}

func TestPatrolAndEndless(t *testing.T) {
	ps := patrol.NewService()
	t0 := time.Now()
	if _, err := ps.Start(1, 5, 10, 500, 500, t0); err != patrol.ErrStageNotCleared {
		t.Fatalf("expected ErrStageNotCleared, got %v", err)
	}
	sess, err := ps.Start(1, 20, 10, 1000, 4000, t0)
	if err != nil {
		t.Fatalf("start patrol failed: %v", err)
	}
	if _, err := ps.Claim(1, t0.Add(10*time.Second)); err != patrol.ErrPatrolNotReady {
		t.Fatalf("expected ErrPatrolNotReady, got %v", err)
	}
	rew, err := ps.Claim(1, t0.Add(time.Duration(sess.DurationSec)*time.Second))
	if err != nil || rew.Gold <= 0 {
		t.Fatalf("expected valid patrol reward, err=%v rew=%+v", err, rew)
	}
	if _, err := ps.Claim(1, t0.Add(time.Hour*5)); err != patrol.ErrAlreadyClaimed {
		t.Fatalf("expected ErrAlreadyClaimed on double claim, got %v", err)
	}

	ladder := rank.NewLadder(1)
	if err := ladder.Submit(79, rank.Entry{PlayerID: 1, Wave: 10, DurationSec: 60}, 5000); err != rank.ErrEndlessLocked {
		t.Fatalf("expected ErrEndlessLocked, got %v", err)
	}
	if err := ladder.Submit(85, rank.Entry{PlayerID: 1, Wave: 50, DurationSec: 5}, 5000); err != rank.ErrScoreImplausible {
		t.Fatalf("expected ErrScoreImplausible, got %v", err)
	}
	if err := ladder.Submit(85, rank.Entry{PlayerID: 1, Wave: 10, DurationSec: 80}, 5000); err != nil {
		t.Fatalf("expected valid endless submit, got %v", err)
	}
	if top := ladder.TopN(10); len(top) != 1 || top[0].PlayerID != 1 {
		t.Fatalf("unexpected ladder top: %+v", top)
	}
}

func TestShopPayAdAndGM(t *testing.T) {
	// Shop daily limit & cross-day reset
	sh := shop.NewService()
	day1 := time.Date(2026, 12, 9, 18, 0, 0, 0, time.FixedZone("CST", 8*3600))
	day2 := day1.Add(24 * time.Hour)
	for i := 0; i < 3; i++ {
		if _, _, err := sh.Buy(1, "gold_mat_mid", 10000, day1); err != nil {
			t.Fatalf("buy %d failed: %v", i, err)
		}
	}
	if _, _, err := sh.Buy(1, "gold_mat_mid", 10000, day1); err != shop.ErrDailyLimitReached {
		t.Fatalf("expected ErrDailyLimitReached, got %v", err)
	}
	if _, _, err := sh.Buy(1, "gold_mat_mid", 10000, day2); err != nil {
		t.Fatalf("expected next day reset, got %v", err)
	}

	// WeChat Virtual Pay HMAC verification, idempotency & reconciliation
	ps := pay.NewService("test_secret")
	ps.CreateOrder("ord_1", 1, "dia_600", 600, 60)
	payload := `{"orderId":"ord_1","amount":600}`
	if _, _, err := ps.HandleCallback("ord_1", payload, "bad_sig"); err != pay.ErrInvalidSignature {
		t.Fatalf("expected ErrInvalidSignature, got %v", err)
	}
	sig := ps.Sign(payload)
	delivered, dia, err := ps.HandleCallback("ord_1", payload, sig)
	if err != nil || !delivered || dia != 60 {
		t.Fatalf("first callback failed: delivered=%v dia=%d err=%v", delivered, dia, err)
	}
	delivered2, dia2, err := ps.HandleCallback("ord_1", payload, sig)
	if err != nil || delivered2 || dia2 != 0 {
		t.Fatalf("idempotent replay should not double credit: delivered=%v dia=%d err=%v", delivered2, dia2, err)
	}
	ps.CreateOrder("ord_drop", 1, "dia_3000", 3000, 300)
	_ = ps.MarkPaidWithoutDelivery("ord_drop")
	if rec := ps.ReconcilePaidUndelivered(); len(rec) != 1 || rec[0].OrderID != "ord_drop" {
		t.Fatalf("expected 1 reconciled dropped order, got %+v", rec)
	}

	// Ad daily cap & incomplete guard
	ads := ad.NewService()
	if _, err := ads.ClaimReward(1, "revive", false, day1); err != ad.ErrAdNotCompleted {
		t.Fatalf("expected ErrAdNotCompleted, got %v", err)
	}
	for i := 0; i < 3; i++ {
		if _, err := ads.ClaimReward(1, "revive", true, day1); err != nil {
			t.Fatalf("ad %d failed: %v", i, err)
		}
	}
	if _, err := ads.ClaimReward(1, "revive", true, day1); err != ad.ErrDailyCapExceeded {
		t.Fatalf("expected ErrDailyCapExceeded, got %v", err)
	}

	// GM audit log
	gms := gm.NewService()
	gms.SetAnnouncement("admin_01", "S1 赛季开启")
	gms.SetBanned("admin_01", 999, true, "cheat_speedhack")
	if !gms.IsBanned(999) || len(gms.AuditLogs()) != 2 {
		t.Fatalf("expected ban active & 2 audit logs, got %d", len(gms.AuditLogs()))
	}
}
