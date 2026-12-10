package patrol

import (
	"errors"
	"math"
	"sync"
	"time"
)

var (
	ErrStageNotCleared = errors.New("can only patrol already cleared mainline stages")
	ErrPatrolActive    = errors.New("patrol already in progress")
	ErrPatrolNotFound  = errors.New("no active patrol session")
	ErrPatrolNotReady  = errors.New("patrol not completed yet according to server clock")
	ErrAlreadyClaimed  = errors.New("patrol reward already claimed")
)

type Session struct {
	PlayerID    int64
	StageID     int
	StartedAt   time.Time
	DurationSec int
	Claimed     bool
}

type Reward struct {
	Gold       int64 `json:"gold"`
	MaterialID int   `json:"materialId"`
	MatCount   int   `json:"matCount"`
}

// ComputeDurationSec mirrors Client PatrolAndEndlessFormula.ComputePatrolDurationSec (F8.4).
func ComputeDurationSec(recommendedPower, playerPower int) int {
	const baseDur = 3600.0
	const minDur = 300
	if recommendedPower < 1 {
		recommendedPower = 1
	}
	if playerPower < 1 {
		playerPower = 1
	}
	ratio := math.Max(0.5, float64(playerPower)/float64(recommendedPower))
	dur := int(math.Round(baseDur / math.Pow(ratio, 0.75)))
	if dur < minDur {
		return minDur
	}
	if dur > int(baseDur*2) {
		return int(baseDur * 2)
	}
	return dur
}

type Service struct {
	mu       sync.Mutex
	sessions map[int64]*Session
}

func NewService() *Service {
	return &Service{sessions: make(map[int64]*Session)}
}

func (s *Service) Start(playerID int64, clearedLevel, stageID, recommendedPower, playerPower int, now time.Time) (*Session, error) {
	if stageID <= 0 || stageID > clearedLevel {
		return nil, ErrStageNotCleared
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	if cur, ok := s.sessions[playerID]; ok && !cur.Claimed {
		return nil, ErrPatrolActive
	}
	sess := &Session{
		PlayerID:    playerID,
		StageID:     stageID,
		StartedAt:   now,
		DurationSec: ComputeDurationSec(recommendedPower, playerPower),
		Claimed:     false,
	}
	s.sessions[playerID] = sess
	return sess, nil
}

// Claim strictly checks server-side clock (immune to client clock tampering, F8.4).
func (s *Service) Claim(playerID int64, now time.Time) (Reward, error) {
	s.mu.Lock()
	defer s.mu.Unlock()
	sess, ok := s.sessions[playerID]
	if !ok {
		return Reward{}, ErrPatrolNotFound
	}
	if sess.Claimed {
		return Reward{}, ErrAlreadyClaimed
	}
	if now.Sub(sess.StartedAt) < time.Duration(sess.DurationSec)*time.Second {
		return Reward{}, ErrPatrolNotReady
	}
	sess.Claimed = true
	matID := 101
	if sess.StageID >= 60 {
		matID = 103
	} else if sess.StageID >= 25 {
		matID = 102
	}
	return Reward{
		Gold:       200 + int64(sess.StageID)*45,
		MaterialID: matID,
		MatCount:   10 + sess.StageID/2,
	}, nil
}
