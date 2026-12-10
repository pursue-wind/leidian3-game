package forge

import (
	"errors"
	"math"

	"leidian3/server/internal/cfg"
)

const (
	QualityBroken           = 0
	QualityCommon           = 1
	QualityRare             = 2
	QualityLegendary        = 3
	QualityMythic           = 4
	QualityAncientLegendary = 5
	QualityAncientMythic    = 6
)

var (
	ErrBrokenCannotEnhance = errors.New("broken quality equipment cannot be enhanced")
	ErrMaxEnhanceReached   = errors.New("equipment already at max enhance level 15")
	ErrMythicPowerUnique   = errors.New("mythic equipment power is unique and cannot be copied or replaced")
	ErrIllegalModMaxed     = errors.New("equipment already has the maximum 1 extra affix slot")
	ErrFeatureLocked       = errors.New("feature locked for current player level")
)

type EquipRecord struct {
	ID         int64
	Quality    int
	Enhance    int
	PowerID    int
	ExtraSlots int
}

type EnhanceQuote struct {
	MaterialID int
	Count      int
	Gold       int64
}

// QuoteEnhance computes authoritative enhance cost per F7.1:
// - Broken cannot enhance
// - Levels 1-5 common, 6-10 mid, 11-13 high, 14-15 ultimate materials
// - Legendary / Mythic / Ancient consume 2x materials
func QuoteEnhance(tables *cfg.Tables, playerLevel int, eq EquipRecord) (EnhanceQuote, error) {
	if rule, ok := tables.Unlocks["sys_enhance"]; ok && playerLevel < rule.UnlockLevel {
		return EnhanceQuote{}, ErrFeatureLocked
	}
	if eq.Quality == QualityBroken {
		return EnhanceQuote{}, ErrBrokenCannotEnhance
	}
	if eq.Enhance >= tables.Global.MaxEnhanceLevel {
		return EnhanceQuote{}, ErrMaxEnhanceReached
	}
	nextLv := eq.Enhance + 1
	for _, c := range tables.EquipRules.EnhanceCosts {
		if c.Level == nextLv {
			mult := 1.0
			if eq.Quality >= QualityLegendary {
				mult = 2.0
			}
			return EnhanceQuote{
				MaterialID: c.MaterialID,
				Count:      int(math.Ceil(float64(c.BaseCount) * mult)),
				Gold:       c.Gold,
			}, nil
		}
	}
	return EnhanceQuote{}, ErrMaxEnhanceReached
}

// ReforgeMultiplier implements F7.3 (+50% Legendary, +100% Mythic).
func ReforgeMultiplier(quality int) float64 {
	if quality == QualityMythic || quality == QualityAncientMythic {
		return 2.0
	}
	if quality == QualityLegendary || quality == QualityAncientLegendary {
		return 1.5
	}
	return 1.0
}

// ValidatePowerCopy enforces F7.7: Mythic powers are unique and immutable.
func ValidatePowerCopy(eq EquipRecord) error {
	if eq.Quality == QualityMythic || eq.Quality == QualityAncientMythic {
		return ErrMythicPowerUnique
	}
	return nil
}

// ValidateIllegalMod enforces F7.4: max 1 extra affix slot.
func ValidateIllegalMod(eq EquipRecord, maxSlots int) error {
	if eq.ExtraSlots >= maxSlots {
		return ErrIllegalModMaxed
	}
	return nil
}

// ComputeRepairCost calculates gold required to restore missing durability (F7.2).
func ComputeRepairCost(currentDurability, maxDurability int) int64 {
	if currentDurability >= maxDurability {
		return 0
	}
	return int64(maxDurability-currentDurability) * 5
}

// DecomposeOutput returns material ID and count for a given equipment quality (F7.5).
func DecomposeOutput(quality int) (materialID int, count int, extractsPower bool) {
	switch quality {
	case QualityBroken, QualityCommon:
		return 101, 5 + quality*4, false
	case QualityRare:
		return 102, 5 + quality*4, false
	case QualityLegendary, QualityAncientLegendary:
		return 103, 5 + quality*4, true
	default:
		// Mythic / AncientMythic: yields ultimate material, power is unique and NOT extracted
		return 104, 5 + quality*4, false
	}
}
