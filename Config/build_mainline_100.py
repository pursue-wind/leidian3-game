#!/usr/bin/env python3
"""Generates full 100-stage mainline config (Config/Datas/mainline_100.json)."""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BOSSES_PATH = os.path.join(ROOT, "Config", "Datas", "bosses.json")
OUT_PATH = os.path.join(ROOT, "Config", "Datas", "mainline_100.json")

CHAPTER_THEMES = [
    "大气层边缘", "近地轨道", "电磁云层", "陨石前哨", "熔核带",
    "极寒星环", "蜂群走廊", "引力裂谷", "棱镜要塞", "天穹终焉"
]

def main():
    with open(BOSSES_PATH, "r", encoding="utf-8") as f:
        bosses = json.load(f)
    boss_by_stage = {b["stage"]: b["id"] for b in bosses if b["kind"] == "Mainline"}

    stages = []
    for lv in range(1, 101):
        chap = (lv - 1) // 10
        sub = ((lv - 1) % 10) + 1
        rec_power = int(round(100.0 * (1.068 ** (lv - 1))))
        is_boss = (lv % 10 == 0)
        boss_id = boss_by_stage.get(lv, f"boss_{(chap + 1):02d}_elite_guard")
        if is_boss:
            boss_id = boss_by_stage[lv]
        stages.append({
            "id": lv,
            "chapter": chap + 1,
            "name": f"第{lv}关：{CHAPTER_THEMES[chap]}-{sub}",
            "recommendedPower": rec_power,
            "waveCount": 3 + (chap // 3) + (1 if is_boss else 0),
            "isMajorBoss": is_boss,
            "bossId": boss_by_stage[lv] if is_boss else "",
            "armorK": 50 + lv * 4,
            "rewardGold": 150 + lv * 55 + (500 if is_boss else 0),
            "legendaryDropRate": round(min(0.28, 0.02 + lv * 0.0025 + (0.08 if is_boss else 0.0)), 4),
            "skillBookDropRate": round(min(0.45, 0.08 + (0.20 if is_boss else 0.0)), 4)
        })

    with open(OUT_PATH, "w", encoding="utf-8") as f:
        json.dump(stages, f, ensure_ascii=False, indent=2)
    print(f"Generated {len(stages)} mainline stages -> {OUT_PATH}")

if __name__ == "__main__":
    main()
