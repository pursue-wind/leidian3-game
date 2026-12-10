-- 代号_雷电 (Leidian3) Core MySQL 8 Schema
-- Supports optimistic locking (version) and request idempotency (op_log.req_id).

CREATE TABLE IF NOT EXISTS player (
    id          BIGINT AUTO_INCREMENT PRIMARY KEY,
    openid      VARCHAR(64) NOT NULL UNIQUE,
    nickname    VARCHAR(64) NOT NULL DEFAULT '',
    level       INT NOT NULL DEFAULT 1,
    gold        BIGINT NOT NULL DEFAULT 0,
    diamond     BIGINT NOT NULL DEFAULT 0,
    skill_pts   INT NOT NULL DEFAULT 0,
    attr_pts    INT NOT NULL DEFAULT 0,
    power       INT NOT NULL DEFAULT 0,
    version     INT NOT NULL DEFAULT 1,
    created_at  TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at  TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS equip (
    id           BIGINT AUTO_INCREMENT PRIMARY KEY,
    player_id    BIGINT NOT NULL,
    cfg_id       INT NOT NULL,
    slot         TINYINT NOT NULL,
    quality      TINYINT NOT NULL,
    enhance      TINYINT NOT NULL DEFAULT 0,
    durability   INT NOT NULL DEFAULT 100,
    affixes      JSON NOT NULL,
    power_id     INT NOT NULL DEFAULT 0,
    extra_slot   TINYINT NOT NULL DEFAULT 0,
    ancient_mask TINYINT NOT NULL DEFAULT 0,
    equipped_pos TINYINT NULL,
    locked       TINYINT NOT NULL DEFAULT 0,
    created_at   TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_equip_player (player_id),
    CONSTRAINT fk_equip_player FOREIGN KEY (player_id) REFERENCES player(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS item (
    player_id BIGINT NOT NULL,
    item_id   INT NOT NULL,
    count     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (player_id, item_id),
    CONSTRAINT fk_item_player FOREIGN KEY (player_id) REFERENCES player(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS battle (
    id         BIGINT AUTO_INCREMENT PRIMARY KEY,
    player_id  BIGINT NOT NULL,
    stage_id   INT NOT NULL,
    seed       BIGINT UNSIGNED NOT NULL,
    start_at   TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    end_at     TIMESTAMP NULL,
    status     TINYINT NOT NULL DEFAULT 0 COMMENT '0=Running,1=Victory,2=Defeat,3=Rejected',
    result     JSON NULL,
    INDEX idx_battle_player (player_id, start_at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS patrol (
    player_id    BIGINT PRIMARY KEY,
    stage_id     INT NOT NULL,
    start_at     TIMESTAMP NOT NULL,
    duration_sec INT NOT NULL,
    claimed      TINYINT NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS orders (
    id         VARCHAR(64) PRIMARY KEY,
    player_id  BIGINT NOT NULL,
    product_id VARCHAR(64) NOT NULL,
    amount_fen INT NOT NULL,
    status     TINYINT NOT NULL DEFAULT 0 COMMENT '0=Created,1=Paid,2=Delivered,3=Refunded',
    wx_order   JSON NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    INDEX idx_orders_player (player_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS op_log (
    id         BIGINT AUTO_INCREMENT PRIMARY KEY,
    player_id  BIGINT NOT NULL,
    op         VARCHAR(32) NOT NULL,
    req_id     VARCHAR(64) NOT NULL UNIQUE,
    delta      JSON NOT NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_oplog_player (player_id, created_at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
