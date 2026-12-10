package rank

import (
	"errors"
	"sort"
	"sync"
)

var (
	ErrEndlessLocked = errors.New("endless mode unlocks at Lv.80")
	ErrScoreImplausible = errors.New("endless score exceeds plausible DPS * time ceiling")
)

type Entry struct {
	PlayerID    int64 `json:"playerId"`
	Nickname    string `json:"nickname"`
	Wave        int   `json:"wave"`
	DurationSec int   `json:"durationSec"`
	Score       int64 `json:"score"`
}

func ComputeScore(wave, durationSec int) int64 {
	if durationSec < 1 {
		durationSec = 1
	}
	if durationSec > 99999 {
		durationSec = 99999
	}
	return int64(wave)*100000 + int64(100000-durationSec)
}

// Ladder models Redis ZSET endless leaderboard with season reset & anti-cheat (F8.3).
type Ladder struct {
	mu      sync.RWMutex
	Season  int
	entries map[int64]Entry
}

func NewLadder(season int) *Ladder {
	return &Ladder{Season: season, entries: make(map[int64]Entry)}
}

func (l *Ladder) Submit(playerLevel int, e Entry, playerMaxDPS float64) error {
	if playerLevel < 80 {
		return ErrEndlessLocked
	}
	// Anti-cheat: each endless wave requires at least 4s and scales HP exponentially
	minTimeSec := e.Wave * 4
	if e.Wave <= 0 || e.DurationSec < minTimeSec {
		return ErrScoreImplausible
	}
	if playerMaxDPS > 0 {
		// Rough HP sum threshold per wave
		requiredMinTotalDmg := float64(e.Wave*e.Wave) * 500.0
		if playerMaxDPS*float64(e.DurationSec)*4.0 < requiredMinTotalDmg {
			return ErrScoreImplausible
		}
	}
	e.Score = ComputeScore(e.Wave, e.DurationSec)

	l.mu.Lock()
	defer l.mu.Unlock()
	if prev, ok := l.entries[e.PlayerID]; !ok || e.Score > prev.Score {
		l.entries[e.PlayerID] = e
	}
	return nil
}

func (l *Ladder) TopN(limit int) []Entry {
	l.mu.RLock()
	list := make([]Entry, 0, len(l.entries))
	for _, v := range l.entries {
		list = append(list, v)
	}
	l.mu.RUnlock()

	sort.Slice(list, func(i, j int) bool {
		if list[i].Score != list[j].Score {
			return list[i].Score > list[j].Score
		}
		return list[i].PlayerID < list[j].PlayerID
	})
	if limit > 0 && len(list) > limit {
		list = list[:limit]
	}
	return list
}

func (l *Ladder) ResetSeason() {
	l.mu.Lock()
	defer l.mu.Unlock()
	l.Season++
	l.entries = make(map[int64]Entry)
}
