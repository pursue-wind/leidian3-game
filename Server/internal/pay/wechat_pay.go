package pay

import (
	"crypto/hmac"
	"crypto/sha256"
	"encoding/hex"
	"errors"
	"sync"
	"time"
)

var (
	ErrInvalidSignature = errors.New("wechat pay callback signature mismatch")
	ErrOrderNotFound    = errors.New("payment order not found")
)

const (
	StatusCreated   = 0
	StatusPaid      = 1
	StatusDelivered = 2
)

type Order struct {
	OrderID    string    `json:"orderId"`
	PlayerID   int64     `json:"playerId"`
	ProductID  string    `json:"productId"`
	AmountFen  int       `json:"amountFen"`
	Diamonds   int64     `json:"diamonds"`
	Status     int       `json:"status"`
	CreatedAt  time.Time `json:"createdAt"`
}

// Service implements WeChat Virtual Payment order creation, HMAC callback verification,
// idempotent delivery, and reconciliation for dropped callbacks (F9.4).
type Service struct {
	mu     sync.Mutex
	secret []byte
	orders map[string]*Order
}

func NewService(appSecret string) *Service {
	return &Service{
		secret: []byte(appSecret),
		orders: make(map[string]*Order),
	}
}

func (s *Service) Sign(payload string) string {
	mac := hmac.New(sha256.New, s.secret)
	mac.Write([]byte(payload))
	return hex.EncodeToString(mac.Sum(nil))
}

func (s *Service) CreateOrder(orderID string, playerID int64, productID string, amountFen int, diamonds int64) *Order {
	s.mu.Lock()
	defer s.mu.Unlock()
	o := &Order{
		OrderID:   orderID,
		PlayerID:  playerID,
		ProductID: productID,
		AmountFen: amountFen,
		Diamonds:  diamonds,
		Status:    StatusCreated,
		CreatedAt: time.Now(),
	}
	s.orders[orderID] = o
	return o
}

// HandleCallback verifies HMAC signature and delivers diamonds idempotently (never double-credits).
func (s *Service) HandleCallback(orderID, rawPayload, signature string) (deliveredNow bool, diamonds int64, err error) {
	expected := s.Sign(rawPayload)
	if !hmac.Equal([]byte(expected), []byte(signature)) {
		return false, 0, ErrInvalidSignature
	}

	s.mu.Lock()
	defer s.mu.Unlock()
	o, ok := s.orders[orderID]
	if !ok {
		return false, 0, ErrOrderNotFound
	}
	if o.Status == StatusDelivered {
		// Idempotent replay: success without granting diamonds again
		return false, 0, nil
	}
	o.Status = StatusDelivered
	return true, o.Diamonds, nil
}

// MarkPaidWithoutDelivery simulates a dropped delivery for reconciliation testing.
func (s *Service) MarkPaidWithoutDelivery(orderID string) error {
	s.mu.Lock()
	defer s.mu.Unlock()
	o, ok := s.orders[orderID]
	if !ok {
		return ErrOrderNotFound
	}
	if o.Status == StatusCreated {
		o.Status = StatusPaid
	}
	return nil
}

// ReconcilePaidUndelivered scans StatusPaid orders and delivers missed diamonds (F9.4).
func (s *Service) ReconcilePaidUndelivered() []Order {
	s.mu.Lock()
	defer s.mu.Unlock()
	var recovered []Order
	for _, o := range s.orders {
		if o.Status == StatusPaid {
			o.Status = StatusDelivered
			recovered = append(recovered, *o)
		}
	}
	return recovered
}
