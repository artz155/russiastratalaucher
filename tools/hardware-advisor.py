#!/usr/bin/env python3
"""PolyStrata Launcher - cross-platform hardware advisor (text/JSON)."""
from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT))

from webui.launcher import Hardware, advise, load_settings, build  # noqa: E402


def main() -> int:
    hw = Hardware().detect()
    settings = load_settings()
    a = advise(hw.as_dict(), settings)
    cfg, args, warnings, cmd = build(settings, hw.as_dict())
    if "--json" in sys.argv:
        print(json.dumps({"hardware": hw.as_dict(), "settings": settings, "advice": a,
                          "warnings": warnings, "command": cmd, "args": args},
                         ensure_ascii=False, indent=4))
        return 0
    print("PolyStrata — авто-рекомендации по железу")
    print(f"ОС: {hw.os_name}")
    print(f"CPU: {hw.cpu} · {hw.cores}/{hw.logical} · RAM {hw.ram_total_gb} ГБ "
          f"({hw.ram_free_gb} ГБ свободно)")
    print(f"GPU: {hw.gpu or 'не найдена'} · {hw.vram_gb} ГБ VRAM · драйвер {hw.driver or '—'}"
          f"{' · compute ' + hw.compute if hw.compute else ''}")
    print(f"Диск: свободно {hw.disk_free_gb} ГБ")
    print()
    print(f"Квант: {a['quant']} (оценка RAM {a['ram_floor_gb']} ГБ)")
    print(f"Контекст: {a['context']} токенов")
    print(f"KV: {a['kv']}")
    print(f"BasinKV: {'включить (' + a['basinkv_index'] + ', ' + a['basinkv_kv_quant'] + ')' if a['basinkv'] else 'не нужен'}")
    print(f"PLE: {'--ple-direct' if a['ple'] == 'direct' else 'в RAM'}")
    print(f"VRAM pool: {'да' if a['vram_pool'] else 'нет'} · резерв {a['vram_reserve_mib']} МБ")
    print(f"Потоки CPU: {a['threads']} · prompt batch: {a['prompt_batch']} · параллельно: {a['parallel']}")
    print(f"Cold LUT: {'--cold-q2-lut' if a['cold_q2_lut'] else 'нет'}")
    if a["extra_args"]:
        print("Доп. аргументы: " + " ".join(a["extra_args"]))
    if a["driver_ok"] is False:
        print("Драйвер NVIDIA ниже 580 — обновите: https://www.nvidia.com/drivers")
    for note in a["notes"]:
        print("• " + note)
    print()
    print("Что скачать: https://github.com/simplexai-labs/PolyStrata и GGUF Qwen4 "
          "(https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF).")
    if warnings:
        print("Предупреждения:")
        for w in warnings:
            print("  ! " + w)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
