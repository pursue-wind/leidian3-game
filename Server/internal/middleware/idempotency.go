package middleware

import (
	"bytes"
	"net/http"
	"sync"
)

type cachedResponse struct {
	Status int
	Body   []byte
}

// IdempotencyStore caches responses keyed by X-Req-Id so retried write requests
// never double-charge or double-grant rewards (F0.7 / F0.8).
type IdempotencyStore struct {
	mu    sync.RWMutex
	cache map[string]cachedResponse
}

func NewIdempotencyStore() *IdempotencyStore {
	return &IdempotencyStore{cache: make(map[string]cachedResponse)}
}

type captureWriter struct {
	http.ResponseWriter
	status int
	buf    bytes.Buffer
}

func (w *captureWriter) WriteHeader(code int) {
	w.status = code
	w.ResponseWriter.WriteHeader(code)
}

func (w *captureWriter) Write(p []byte) (int, error) {
	w.buf.Write(p)
	return w.ResponseWriter.Write(p)
}

func (s *IdempotencyStore) Wrap(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.Method == http.MethodGet || r.Method == http.MethodHead {
			next.ServeHTTP(w, r)
			return
		}
		reqID := r.Header.Get("X-Req-Id")
		if reqID == "" {
			next.ServeHTTP(w, r)
			return
		}

		s.mu.RLock()
		if hit, ok := s.cache[reqID]; ok {
			s.mu.RUnlock()
			w.Header().Set("Content-Type", "application/json")
			w.Header().Set("X-Idempotent-Replay", "1")
			w.WriteHeader(hit.Status)
			_, _ = w.Write(hit.Body)
			return
		}
		s.mu.RUnlock()

		cw := &captureWriter{ResponseWriter: w, status: http.StatusOK}
		next.ServeHTTP(cw, r)

		if cw.status >= 200 && cw.status < 500 {
			s.mu.Lock()
			s.cache[reqID] = cachedResponse{Status: cw.status, Body: append([]byte(nil), cw.buf.Bytes()...)}
			s.mu.Unlock()
		}
	})
}
