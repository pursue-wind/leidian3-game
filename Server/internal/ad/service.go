package ad

import (
	"errors"
	"sync"
	"time"
)

var (
	ErrAdNotCompleted    = errors.New("rewarded video was closed before completion")
	ErrUnknownPlacement  = errors.New("unknown ad placement")
	ErrDailyCapExceeded  = errors.New("daily rewarded ad cap exceeded")
)

type Service struct {
	mu     sync.Mutex
	caps   map[string]int
	counts map[string]int // date:player:placement
	locCST *time.Location
}

func NewService() *Service {
	return &Service{
		caps: map[string]int{
			"revive":       3,
			"double_loot":  5,
			"patrol_boost": 3,
		},
		counts: make(map[string]int),
		locCST: time.FixedZone("CST", 8*3600),
	}
}

// ClaimReward enforces isEnded == true and server-side daily caps per placement (F9.5).
func (s *Service) ClaimReward(playerID int64, placement string, isEnded bool, now time.Time) (int, error) {
	if !isEnded {
		return 0, ErrAdNotCompleted
	}
	capVal, ok := s.caps[placement]
	if !ok {
		return 0, ErrUnknownPlacement
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	key := now.In(s.locCST).Format("2006-01-02") + ":" + placement + ":" + string(rune(playerID%100000))
	if s.counts[key] >= capVal {
		return 0, ErrDailyCapExceeded
	}
	s.counts[key]++
	return capVal - s.counts[key], nil
}
