package gm

import (
	"sync"
	"time"
)

type AuditEntry struct {
	Operator  string    `json:"operator"`
	Action    string    `json:"action"`
	Target    string    `json:"target"`
	Detail    string    `json:"detail"`
	Timestamp time.Time `json:"timestamp"`
}

// Service manages hot-reload announcements, player bans, reward grants, and mandatory audit logs (F9.11).
type Service struct {
	mu           sync.RWMutex
	announcement string
	banned       map[int64]bool
	auditLogs    []AuditEntry
}

func NewService() *Service {
	return &Service{
		announcement: "欢迎体验《代号·雷电》！",
		banned:       make(map[int64]bool),
	}
}

func (s *Service) SetAnnouncement(operator, text string) {
	s.mu.Lock()
	defer s.mu.Unlock()
	s.announcement = text
	s.auditLogs = append(s.auditLogs, AuditEntry{
		Operator: operator, Action: "SET_ANNOUNCEMENT", Target: "global", Detail: text, Timestamp: time.Now(),
	})
}

func (s *Service) GetAnnouncement() string {
	s.mu.RLock()
	defer s.mu.RUnlock()
	return s.announcement
}

func (s *Service) SetBanned(operator string, playerID int64, ban bool, reason string) {
	s.mu.Lock()
	defer s.mu.Unlock()
	s.banned[playerID] = ban
	action := "UNBAN_PLAYER"
	if ban {
		action = "BAN_PLAYER"
	}
	s.auditLogs = append(s.auditLogs, AuditEntry{
		Operator: operator, Action: action, Target: reason, Detail: reason, Timestamp: time.Now(),
	})
}

func (s *Service) IsBanned(playerID int64) bool {
	s.mu.RLock()
	defer s.mu.RUnlock()
	return s.banned[playerID]
}

func (s *Service) AuditLogs() []AuditEntry {
	s.mu.RLock()
	defer s.mu.RUnlock()
	out := make([]AuditEntry, len(s.auditLogs))
	copy(out, s.auditLogs)
	return out
}
