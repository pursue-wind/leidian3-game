#!/usr/bin/env python3
"""
Concurrent HTTP load tester for Leidian3 Go API server (F0.7 & F10.5).
Targets: login P99 < 100ms @ 500 QPS, settle P99 < 200ms.
Usage: python Tools/load_test.py --url http://127.0.0.1:8080/health --requests 500 --concurrency 25
"""
import argparse
import concurrent.futures
import json
import statistics
import time
import urllib.request


def hit_once(url: str, body: bytes | None, idx: int) -> tuple[bool, float]:
    t0 = time.perf_counter()
    req = urllib.request.Request(url, data=body, method="POST" if body else "GET")
    req.add_header("X-Req-Id", f"loadtest_{int(time.time())}_{idx}")
    if body:
        req.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(req, timeout=5) as resp:
            ok = (200 <= resp.status < 300)
            resp.read()
    except Exception:
        ok = False
    return ok, (time.perf_counter() - t0) * 1000.0


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--url", default="http://127.0.0.1:8080/health")
    p.add_argument("--requests", type=int, default=500)
    p.add_argument("--concurrency", type=int, default=25)
    p.add_argument("--json-body", default="")
    args = p.parse_args()

    body = args.json_body.encode("utf-8") if args.json_body else None
    t_start = time.perf_counter()
    latencies = []
    ok_count = 0

    with concurrent.futures.ThreadPoolExecutor(max_workers=args.concurrency) as ex:
        futs = [ex.submit(hit_once, args.url, body, i) for i in range(args.requests)]
        for f in concurrent.futures.as_completed(futs):
            ok, ms = f.result()
            if ok:
                ok_count += 1
            latencies.append(ms)

    wall = time.perf_counter() - t_start
    latencies.sort()
    p50 = latencies[int(len(latencies) * 0.50)]
    p95 = latencies[int(len(latencies) * 0.95)]
    p99 = latencies[min(len(latencies) - 1, int(len(latencies) * 0.99))]
    qps = args.requests / max(0.001, wall)
    print(json.dumps({
        "url": args.url,
        "requests": args.requests,
        "success": ok_count,
        "qps": round(qps, 1),
        "p50_ms": round(p50, 2),
        "p95_ms": round(p95, 2),
        "p99_ms": round(p99, 2),
        "mean_ms": round(statistics.mean(latencies), 2)
    }, indent=2))


if __name__ == "__main__":
    main()
