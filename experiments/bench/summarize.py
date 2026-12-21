"""Matches macmon samples to the phases of a CoreCheck benchmark and prints a Markdown table.

    macmon pipe -i 1000 > sensors.jsonl &      # brew install macmon (no sudo needed)
    dotnet run --project ../../PopTranslator.Windows/CoreCheck -- --bench --out bench.json
    kill %1
    python3 summarize.py bench.json sensors.jsonl
"""
import json
import sys
from datetime import datetime


def mean(xs):
    xs = [x for x in xs if x is not None]
    return sum(xs) / len(xs) if xs else None


def peak(xs):
    xs = [x for x in xs if x is not None]  # macmon sometimes has no reading for a sensor
    return max(xs) if xs else None


def fmt(x, unit="", digits=1):
    return "-" if x is None else f"{x:.{digits}f}{unit}"


def main():
    bench = json.load(open(sys.argv[1], encoding="utf-8"))
    samples = []
    for line in open(sys.argv[2]):
        if not line.strip():
            continue
        s = json.loads(line)
        s["ms"] = datetime.fromisoformat(s["timestamp"]).timestamp() * 1000
        samples.append(s)

    print("| 구간 | 초 | 칩 전력 (CPU+GPU) | 노트북 전체 전력 | CPU / GPU 온도 평균 (최고) | 팬 | GPU 사용 | RAM 사용 |")
    print("|---|---|---|---|---|---|---|---|")
    for phase in bench["phases"]:
        inside = [s for s in samples if phase["start"] <= s["ms"] <= phase["end"]]
        if not inside:
            continue
        seconds = (phase["end"] - phase["start"]) / 1000
        chip = mean(s["all_power"] for s in inside)
        cpu_w = mean(s["cpu_power"] for s in inside)
        gpu_w = mean(s["gpu_power"] for s in inside)
        system = mean(s["sys_power"] for s in inside)
        cpu_t = mean(s["temp"]["cpu_temp_avg"] for s in inside)
        gpu_t = mean(s["temp"]["gpu_temp_avg"] for s in inside)
        cpu_max = peak(s["temp"]["cpu_temp_avg"] for s in inside)
        gpu_max = peak(s["temp"]["gpu_temp_avg"] for s in inside)
        fans = mean(sum(f["rpm"] for f in s["fans"]) / max(1, len(s["fans"])) for s in inside)
        gpu_use = mean(s["gpu_usage"][1] * 100 for s in inside)
        ram = mean(s["memory"]["ram_usage"] / 1e9 for s in inside)
        print(f"| {phase['name']} | {seconds:.0f} | {fmt(chip, ' W')} ({fmt(cpu_w)} + {fmt(gpu_w)}) | {fmt(system, ' W')} "
              f"| {fmt(cpu_t, '°C', 0)} / {fmt(gpu_t, '°C', 0)} ({fmt(cpu_max, '', 0)} / {fmt(gpu_max, '°C', 0)}) "
              f"| {fmt(fans, ' rpm', 0)} | {fmt(gpu_use, '%', 0)} | {fmt(ram, ' GB')} |")
        if phase["name"].startswith("sustain") and len(inside) >= 10:
            first, last = inside[:5], inside[-5:]
            print(f"|  ↳ 시작 → 끝 | | {fmt(mean(s['all_power'] for s in first), ' W')} → {fmt(mean(s['all_power'] for s in last), ' W')} | "
                  f"| GPU {fmt(mean(s['temp']['gpu_temp_avg'] for s in first), '°C', 0)} → {fmt(mean(s['temp']['gpu_temp_avg'] for s in last), '°C', 0)} "
                  f"| {fmt(mean(sum(f['rpm'] for f in s['fans']) / 2 for s in first), '', 0)} → {fmt(mean(sum(f['rpm'] for f in s['fans']) / 2 for s in last), ' rpm', 0)} | | |")


if __name__ == "__main__":
    main()
