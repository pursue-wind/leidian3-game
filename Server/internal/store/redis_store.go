package store

import (
	"sync"
	"time"
)

// RateLimiter implements a per-key sliding-window token bucket (F0.7 / F10.5).
type RateLimiter struct {
	mu      sync.Mutex
	limit   int
	window  time.Duration
	buckets map[string][]time.Time
}

func NewRateLimiter(limit int, window time.Duration) *RateLimiter {
	return &RateLimiter{
		limit:   limit,
		window:  window,
		buckets: make(map[string][]time.Time),
	}
}

func (rl *RateLimiter) Allow(key string, now time.Time) bool {
	rl.mu.Lock()
	defer rl.mu.Unlock()

	cutoff := now.Add(-rl.window)
	times := rl.buckets[key]
	keep := times[:0]
	for _, ts := range times {
		if ts.After(cutoff) {
			keep = append(keep, ts)
		}
	}
	if len(keep) >= rl.limit {
		rl.buckets[key] = keep
		return false
	}
	keep = append(keep, now)
	rl.buckets[key] = keep
	return true
}
