package shop

import (
	"errors"
	"sync"
	"time"
)

var (
	ErrOfferNotFound       = errors.New("shop offer not found")
	ErrDailyLimitReached   = errors.New("daily purchase limit reached")
	ErrInsufficientBalance = errors.New("insufficient gold or diamond balance")
)

type Offer struct {
	ID          string `json:"id"`
	Name        string `json:"name"`
	UsesDiamond bool   `json:"usesDiamond"`
	Price       int64  `json:"price"`
	DailyLimit  int    `json:"dailyLimit"`
	ItemID      int    `json:"itemId"`
	Count       int    `json:"count"`
}

type Service struct {
	mu      sync.Mutex
	offers  map[string]Offer
	bought  map[string]int // key = dateKey:playerID:offerID
	locCST  *time.Location
}

func NewService() *Service {
	loc := time.FixedZone("CST", 8*3600)
	s := &Service{
		offers: make(map[string]Offer),
		bought: make(map[string]int),
		locCST: loc,
	}
	s.offers["gold_mat_common"] = Offer{ID: "gold_mat_common", Name: "普通强化材料包", UsesDiamond: false, Price: 500, DailyLimit: 5, ItemID: 101, Count: 20}
	s.offers["gold_mat_mid"] = Offer{ID: "gold_mat_mid", Name: "中级强化材料包", UsesDiamond: false, Price: 1500, DailyLimit: 3, ItemID: 102, Count: 15}
	s.offers["dia_dev_core"] = Offer{ID: "dia_dev_core", Name: "定制开发核心", UsesDiamond: true, Price: 300, DailyLimit: 10, ItemID: 301, Count: 1}
	return s
}

func (s *Service) DateKey(now time.Time) string {
	return now.In(s.locCST).Format("2006-01-02")
}

// Buy validates daily limit against authoritative server CST date (F9.3).
func (s *Service) Buy(playerID int64, offerID string, balance int64, now time.Time) (Offer, int64, error) {
	s.mu.Lock()
	defer s.mu.Unlock()

	offer, ok := s.offers[offerID]
	if !ok {
		return Offer{}, balance, ErrOfferNotFound
	}
	key := s.DateKey(now) + ":" + offerID + ":" + formatInt64(playerID)
	if offer.DailyLimit > 0 && s.bought[key] >= offer.DailyLimit {
		return Offer{}, balance, ErrDailyLimitReached
	}
	if balance < offer.Price {
		return Offer{}, balance, ErrInsufficientBalance
	}
	s.bought[key]++
	return offer, balance - offer.Price, nil
}

func formatInt64(v int64) string {
	if v == 0 {
		return "0"
	}
	var buf [20]byte
	i := len(buf)
	neg := v < 0
	if neg {
		v = -v
	}
	for v > 0 {
		i--
		buf[i] = byte('0' + v%10)
		v /= 10
	}
	if neg {
		i--
		buf[i] = '-'
	}
	return string(buf[i:])
}
