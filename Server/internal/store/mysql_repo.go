package store

import (
	"context"
	"database/sql"
	"errors"
)

var (
	ErrVersionConflict = errors.New("optimistic lock version conflict; retry transaction")
	ErrDuplicateReqID  = errors.New("duplicate req_id in op_log")
)

type PlayerRow struct {
	ID       int64
	OpenID   string
	Level    int
	Gold     int64
	Diamond  int64
	SkillPts int
	AttrPts  int
	Power    int
	Version  int
}

// MySQLRepo encapsulates authoritative SQL transactions, optimistic locking (version),
// and database-level idempotency via op_log(req_id UNIQUE).
type MySQLRepo struct {
	db *sql.DB
}

func NewMySQLRepo(db *sql.DB) *MySQLRepo {
	return &MySQLRepo{db: db}
}

func (r *MySQLRepo) RunInTx(ctx context.Context, fn func(tx *sql.Tx) error) error {
	tx, err := r.db.BeginTx(ctx, nil)
	if err != nil {
		return err
	}
	if err := fn(tx); err != nil {
		_ = tx.Rollback()
		return err
	}
	return tx.Commit()
}

func (r *MySQLRepo) LoadPlayerByOpenID(ctx context.Context, openID string) (*PlayerRow, error) {
	const q = `SELECT id, openid, level, gold, diamond, skill_pts, attr_pts, power, version
               FROM player WHERE openid = ? LIMIT 1`
	row := r.db.QueryRowContext(ctx, q, openID)
	var p PlayerRow
	if err := row.Scan(&p.ID, &p.OpenID, &p.Level, &p.Gold, &p.Diamond, &p.SkillPts, &p.AttrPts, &p.Power, &p.Version); err != nil {
		return nil, err
	}
	return &p, nil
}

// UpdatePlayerOptimistic enforces version CAS to prevent race-condition double spend.
func (r *MySQLRepo) UpdatePlayerOptimistic(ctx context.Context, tx *sql.Tx, p PlayerRow) error {
	const q = `UPDATE player
               SET level = ?, gold = ?, diamond = ?, skill_pts = ?, attr_pts = ?, power = ?, version = version + 1
               WHERE id = ? AND version = ?`
	res, err := tx.ExecContext(ctx, q, p.Level, p.Gold, p.Diamond, p.SkillPts, p.AttrPts, p.Power, p.ID, p.Version)
	if err != nil {
		return err
	}
	affected, err := res.RowsAffected()
	if err != nil {
		return err
	}
	if affected == 0 {
		return ErrVersionConflict
	}
	return nil
}

// RecordOpLog inserts a unique req_id audit entry inside the same DB transaction.
func (r *MySQLRepo) RecordOpLog(ctx context.Context, tx *sql.Tx, playerID int64, op, reqID, deltaJSON string) error {
	const q = `INSERT INTO op_log (player_id, op, req_id, delta) VALUES (?, ?, ?, ?)`
	_, err := tx.ExecContext(ctx, q, playerID, op, reqID, deltaJSON)
	return err
}
