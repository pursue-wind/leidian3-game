package battle

import (
	"crypto/rand"
	"encoding/binary"
	"errors"
	"time"
)

var (
	ErrDurationTooShort = errors.New("battle duration below minimum plausible threshold")
	ErrDamageExceedsCap = errors.New("reported damage exceeds theoretical DPS ceiling")
	ErrInvalidSession   = errors.New("battle session not found or already settled")
)

type Session struct {
	BattleID       int64
	PlayerID       int64
	StageID        int
	Seed           uint64
	PlayerMaxDPS   float64
	MinDurationSec float64
	StartedAt      time.Time
	Settled        bool
}

type SettleRequest struct {
	BattleID         int64   `json:"battleId"`
	Victory          bool    `json:"victory"`
	DurationSec      float64 `json:"durationSec"`
	KillCount        int     `json:"killCount"`
	TotalDamageDealt float64 `json:"totalDamageDealt"`
	TotalDamageTaken float64 `json:"totalDamageTaken"`
}

func GenerateSeed() uint64 {
	var b [8]byte
	_, _ = rand.Read(b[:])
	v := binary.LittleEndian.Uint64(b[:])
	if v == 0 {
		v = uint64(time.Now().UnixNano())
	}
	return v
}

// ValidateSettlement enforces server-side anti-cheat plausibility bounds (F8.5).
func ValidateSettlement(sess *Session, req SettleRequest) error {
	if sess == nil || sess.Settled {
		return ErrInvalidSession
	}
	if req.Victory {
		minDur := sess.MinDurationSec
		if minDur <= 0 {
			minDur = 8.0 // No stage can be legitimately cleared in 0s
		}
		if req.DurationSec < minDur {
			return ErrDurationTooShort
		}
		// Allow 3.5x safety margin for ultimate (+100%), crits, suppress, and burst powers
		maxPlausibleDmg := sess.PlayerMaxDPS * req.DurationSec * 3.5
		if maxPlausibleDmg > 0 && req.TotalDamageDealt > maxPlausibleDmg {
			return ErrDamageExceedsCap
		}
	}
	return nil
}
