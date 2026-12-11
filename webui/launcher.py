#!/usr/bin/env python3
"""PolyStrata Web Launcher - cross-platform local UI for PolyStrata.

Uses only the Python standard library (plus the PolyStrata installation's own .venv).
Works on Windows and Linux; the browser is the user interface.
"""
from __future__ import annotations

import argparse
import ctypes
import json
import os
import platform
import re
import shutil
import signal
import subprocess
import sys
import threading
import time
import urllib.request
import webbrowser
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

APP_VERSION = "1.0.2"
ROOT = Path(__file__).resolve().parent.parent
CONFIG_DIR = ROOT / "config"
PROFILES_DIR = ROOT / "profiles"
LOGS_DIR = ROOT / "logs"
BACKUPS_DIR = CONFIG_DIR / "backups"
LAUNCHER_FILE = CONFIG_DIR / "launcher.json"
ACTIVE_FILE = CONFIG_DIR / "active.json"
SERVER_LOG = LOGS_DIR / "server.log"
ENGINE_LOG = LOGS_DIR / "engine.log"

IS_WINDOWS = os.name == "nt"
IS_LINUX = sys.platform.startswith("linux")
MOCK = os.environ.get("POLYSTRATA_WEB_MOCK") == "1"

DEFAULTS = {
    "Version": 1,
    "EngineDir": "",
    "ModelPath": "",
    "DisplayName": "",
    "Context": 524288,
    "Threads": 0,
    "PleMode": "direct",
    "KvQuant": "fp16",
    "KvResident": False,
    "BasinEnabled": True,
    "BasinResident": 2048,
    "BasinCap": 8,
    "BasinIndex": "quest",
    "BasinKvQuant": "int8",
    "ColdLut": False,
    "ColdQ2Lut": False,
    "RamExpertsAuto": True,
    "RamExpertsMib": -1,
    "VramPool": False,
    "VramReserveMib": 0,
    "RamReserveMib": 0,
    "ExpertProfile": "",
    "VisionEnabled": True,
    "VisionMmproj": "",
    "VisionDevice": "cpu",
    "VisionMaxTokens": 0,
    "Mtp": True,
    "Window": 8,
    "PromptBatch": 1024,
    "Parallel": 1,
    "Port": 8080,
    "ApiMonitor": True,
    "ExtraArgs": "",
    "LastProfile": "Стандартный",
}

DEFAULT_ENGINE = "C:\\polystrat\\stable\\PolyStrata-0.2.20-poly.12\\terminal" if IS_WINDOWS else str(Path.home() / "polystrata" / "terminal")
DEFAULT_PACK = "C:\\polystrat\\PolyStrata-main\\PolyStrata-data\\packs\\qwen4-qwen4-35b-a3b-q4_k_m" if IS_WINDOWS else str(Path.home() / "polystrata" / "PolyStrata-data" / "packs" / "qwen4-qwen4-35b-a3b-q4_k_m")
MODELS_ROOT = Path(os.environ.get("POLYSTRATA_MODELS") or ("C:/models" if IS_WINDOWS else str(Path.home() / "models")))

KNOWN_FLAGS = {
    "--model", "--max-context", "--threads", "--vram-reserve-mib", "--vram-pool", "--layer-split",
    "--expert-gpu", "--expert-gpu-reserve-mib", "--expert-profile", "--no-gpu-experts", "--any-node",
    "--pin-workers", "--window", "--lookup", "--no-draft", "--draft-model", "--dflash2", "--draft-vocab",
    "--draft-vocab-file", "--draft-head-q4", "--no-graphs", "--kv-whole", "--kv-resident", "--basinkv",
    "--kv-sparse", "--basinkv-resident", "--basinkv-cap", "--basinkv-index", "--basinkv-kv-quant",
    "--basinkv-alpha", "--basinkv-beta", "--ple-direct", "--kv", "--expert-swaps", "--ram-experts-mib",
    "--lock-experts", "--cold-lut", "--cold-q2-lut", "--prompt-batch", "--stage-mib", "--stage-ahead",
    "--stage-ring", "--stage-next", "--stage-read-mib", "--cpu-share", "--prompt-cache",
    "--prompt-cache-every", "--conversation-cache-mib", "--conversation-cache-slots",
    "--conversation-cache-min-tokens", "--conversation-cache-min-free-mib", "--pinned-session",
    "--pin-dir", "--pin-cache-mib", "--batch", "--slots", "--batch-mtp", "--check-batch",
    "--check-stagger", "--eos-ids", "--temperature", "--top-k", "--top-p", "--min-p", "--seed",
    "--images", "--image-pad", "--dump-layers", "--top-probs", "--follow", "--tail-skip",
    "--defer-rank", "--route-top", "--attn-requant", "--loop-bf16", "--no-loop-bf16",
    "--loopcd-hidden", "--loop-adapter", "--loop-passes", "--loopcd-ref", "--prompt-int8",
    "--no-prompt-int8", "--skip-weight", "--cache-bias", "--draft-costs",
}


def now_iso() -> str:
    return time.strftime("%Y-%m-%d %H:%M:%S")


def ensure_dirs() -> None:
    for d in (CONFIG_DIR, PROFILES_DIR, LOGS_DIR, BACKUPS_DIR):
        d.mkdir(parents=True, exist_ok=True)


def json_pretty(obj) -> str:
    return json.dumps(obj, ensure_ascii=False, indent=4)


def read_json(path: Path, default=None):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except Exception:
        return default


def write_json(path: Path, obj) -> None:
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json_pretty(obj), encoding="utf-8")
    os.replace(tmp, path)


def backup_file(path: Path, prefix: str = "active") -> None:
    try:
        if not path.exists():
            return
        ensure_dirs()
        name = f"{prefix}-{time.strftime('%Y%m%d-%H%M%S')}.json"
        shutil.copyfile(path, BACKUPS_DIR / name)
        files = sorted(BACKUPS_DIR.glob(f"{prefix}-*.json"))
        for old in files[:-40]:
            try:
                old.unlink()
            except OSError:
                pass
    except OSError:
        pass


# ------------------------------------------------------------------ hardware
class Hardware:
    def __init__(self):
        self.os_name = platform.platform()
        self.cpu = ""
        self.cores = 0
        self.logical = os.cpu_count() or 0
        self.ram_total_gb = 0.0
        self.ram_free_gb = 0.0
        self.gpu_vendor = "none"
        self.gpu = ""
        self.vram_gb = 0.0
        self.driver = ""
        self.compute = ""
        self.disk_free_gb = 0.0
        self.model_root = str(MODELS_ROOT)
        self.dotnet48 = None
        self.python = platform.python_version()

    @staticmethod
    def _run(cmd, timeout=6):
        try:
            p = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout,
                               creationflags=(subprocess.CREATE_NO_WINDOW if IS_WINDOWS else 0))
            return (p.stdout or "") + (p.stderr or "")
        except Exception:
            return ""

    def detect(self) -> "Hardware":
        if IS_WINDOWS:
            self._detect_windows()
        elif IS_LINUX:
            self._detect_linux()
        self.disk_free_gb = self._disk_free()
        return self

    def _detect_windows(self):
        ps = self._run(["powershell", "-NoProfile", "-Command",
                        "$c=Get-CimInstance Win32_Processor|Select-Object -First 1; "
                        "[pscustomobject]@{name=$c.Name;cores=$c.NumberOfCores;logical=$c.NumberOfLogicalProcessors}|ConvertTo-Json -Compress"])
        try:
            d = json.loads(ps.strip().splitlines()[-1])
            self.cpu = (d.get("name") or "").strip()
            self.cores = int(d.get("cores") or 0)
            self.logical = int(d.get("logical") or self.logical)
        except Exception:
            self.cpu = platform.processor()
        try:
            self.dotnet48 = self._dotnet48()
        except Exception:
            pass
        self._gpu_nvidia()
        if self.gpu_vendor == "none":
            ps = self._run(["powershell", "-NoProfile", "-Command",
                            "Get-CimInstance Win32_VideoController|Where-Object {$_.Name -notmatch 'Microsoft|Basic'}|"
                            "Select-Object -First 1 Name,AdapterRAM,DriverVersion|ConvertTo-Json -Compress"])
            try:
                d = json.loads(ps.strip().splitlines()[-1])
                self.gpu = d.get("Name") or ""
                self.driver = d.get("DriverVersion") or ""
                if "NVIDIA" in self.gpu:
                    self.gpu_vendor = "nvidia"
                elif "AMD" in self.gpu or "Radeon" in self.gpu:
                    self.gpu_vendor = "amd"
                if d.get("AdapterRAM"):
                    self.vram_gb = round(float(d["AdapterRAM"]) / 1024 ** 3, 1)
            except Exception:
                pass
        self._memory_windows()

    def _dotnet48(self):
        try:
            import winreg
            key = winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE,
                                 r"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")
            rel, _ = winreg.QueryValueEx(key, "Release")
            return int(rel) >= 528040
        except Exception:
            return None

    def _detect_linux(self):
        try:
            for line in Path("/proc/cpuinfo").read_text(errors="replace").splitlines():
                if line.lower().startswith("model name"):
                    self.cpu = line.split(":", 1)[1].strip()
                    break
        except Exception:
            self.cpu = platform.processor()
        self.cores = len([x for x in Path("/proc/cpuinfo").read_text(errors="replace").splitlines()
                          if x.startswith("processor")]) if Path("/proc/cpuinfo").exists() else self.logical
        try:
            mem = {}
            for line in Path("/proc/meminfo").read_text().splitlines():
                k, v = line.split(":", 1)
                mem[k] = int(v.strip().split()[0])
            self.ram_total_gb = round(mem.get("MemTotal", 0) / 1024 ** 2, 1)
            self.ram_free_gb = round(mem.get("MemAvailable", 0) / 1024 ** 2, 1)
        except Exception:
            pass
        self._gpu_nvidia()
        if self.gpu_vendor == "none":
            out = self._run(["lspci"])
            for line in out.splitlines():
                if "VGA" in line or "3D controller" in line or "Display" in line:
                    self.gpu = line.split(":", 1)[-1].strip()
                    if "NVIDIA" in self.gpu:
                        self.gpu_vendor = "nvidia"
                    elif "AMD" in self.gpu or "Radeon" in self.gpu:
                        self.gpu_vendor = "amd"
                    break

    def _gpu_nvidia(self):
        smi = shutil.which("nvidia-smi")
        if not smi:
            return
        out = self._run([smi, "--query-gpu=name,memory.total,driver_version,compute_cap",
                         "--format=csv,noheader,nounits"])
        line = out.strip().splitlines()[0] if out.strip() else ""
        if not line:
            return
        parts = [x.strip() for x in line.split(",")]
        self.gpu_vendor = "nvidia"
        self.gpu = parts[0]
        try:
            self.vram_gb = round(float(parts[1]) / 1024, 1)
        except Exception:
            pass
        if len(parts) > 2:
            self.driver = parts[2]
        if len(parts) > 3:
            self.compute = parts[3]

    def _memory_windows(self):
        class MEMORYSTATUSEX(ctypes.Structure):
            _fields_ = [("dwLength", ctypes.c_uint32), ("dwMemoryLoad", ctypes.c_uint32),
                        ("ullTotalPhys", ctypes.c_uint64), ("ullAvailPhys", ctypes.c_uint64),
                        ("ullTotalPageFile", ctypes.c_uint64), ("ullAvailPageFile", ctypes.c_uint64),
                        ("ullTotalVirtual", ctypes.c_uint64), ("ullAvailVirtual", ctypes.c_uint64),
                        ("ullAvailExtendedVirtual", ctypes.c_uint64)]
        try:
            m = MEMORYSTATUSEX()
            m.dwLength = ctypes.sizeof(m)
            ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
            self.ram_total_gb = round(m.ullTotalPhys / 1024 ** 3, 1)
            self.ram_free_gb = round(m.ullAvailPhys / 1024 ** 3, 1)
        except Exception:
            pass

    def _disk_free(self):
        try:
            root = Path(self.model_root)
            while not root.exists() and root.parent != root:
                root = root.parent
            return round(shutil.disk_usage(str(root)).free / 1024 ** 3, 1)
        except Exception:
            return 0.0

    def as_dict(self):
        return {
            "os": self.os_name, "cpu": self.cpu, "cores": self.cores, "logical": self.logical,
            "ram_total_gb": self.ram_total_gb, "ram_free_gb": self.ram_free_gb,
            "gpu_vendor": self.gpu_vendor, "gpu": self.gpu, "vram_gb": self.vram_gb,
            "driver": self.driver, "compute": self.compute, "disk_free_gb": self.disk_free_gb,
            "dotnet48": self.dotnet48, "python": self.python,
        }


# ------------------------------------------------------------------ models / engine
def scan_models(root: str):
    out = []
    base = Path(root)
    if not base.exists():
        return out
    for p in base.rglob("*.gguf"):
        if p.name.lower().startswith("mmproj"):
            continue
        m = re.search(r"-(\d{5})-of-(\d{5})\.gguf$", p.name, re.I)
        if m and m.group(1) != "00001":
            continue
        out.append({"path": str(p), "name": p.name, "size_gb": model_size_gb(str(p))})
    out.sort(key=lambda x: x["name"].lower())
    return out


def find_default_model(root: str) -> str:
    models = scan_models(root)
    for m in models:
        if "UD-Q4_K_M-00001-of-00002" in m["name"]:
            return m["path"]
    for m in models:
        if "00001-of-" in m["name"]:
            return m["path"]
    return models[0]["path"] if models else ""


def find_engine() -> str:
    candidates = []
    if IS_WINDOWS:
        candidates.append(Path(DEFAULT_ENGINE))
        base = Path("C:/polystrat/stable")
        if base.exists():
            for d in sorted(base.iterdir(), reverse=True):
                candidates.append(d / "terminal")
    else:
        candidates += [Path.home() / "polystrata" / "terminal", Path("/opt/polystrata/terminal")]
    for c in candidates:
        exe = c / "engine-poly" / ("strata-poly.exe" if IS_WINDOWS else "strata-poly")
        if exe.exists():
            return str(c)
    return ""


def model_size_gb(path: str) -> float:
    try:
        p = Path(path)
        total = p.stat().st_size
        m = re.search(r"00001-of-(\d{5})", p.name)
        if m:
            second = p.with_name(p.name.replace("00001-of-", "00002-of-"))
            if second.exists():
                total += second.stat().st_size
        return round(total / 1024 ** 3, 1)
    except Exception:
        return 0.0


def find_mmproj(model_path: str) -> str:
    try:
        if not model_path:
            return ""
        d = Path(model_path).parent
        if not d.exists():
            return ""
        found = sorted(d.glob("mmproj*.gguf"))
        for p in found:
            if "bf16" in p.name.lower():
                return str(p)
        return str(found[0]) if found else ""
    except Exception:
        return ""


# ------------------------------------------------------------------ settings
def load_settings() -> dict:
    ensure_dirs()
    s = read_json(LAUNCHER_FILE)
    if not isinstance(s, dict):
        s = dict(DEFAULTS)
        s["EngineDir"] = find_engine()
        s["ModelPath"] = find_default_model(str(MODELS_ROOT))
        s["DisplayName"] = ""
        if s["ModelPath"]:
            s["DisplayName"] = re.sub(r"-00001-of-.*$", "", Path(s["ModelPath"]).stem)
        s["VisionMmproj"] = find_mmproj(s["ModelPath"])
        s["VisionEnabled"] = bool(s["VisionMmproj"])
        s["VisionDevice"] = "cpu"
        s["KvResident"] = False
        s["BasinEnabled"] = True
        s["BasinResident"] = 2048
        s["ExpertProfile"] = str(Path(DEFAULT_PACK) / "expert-profile.txt")
        if not Path(s["ExpertProfile"]).exists():
            s["ExpertProfile"] = ""
        save_settings(s)
        if not any(PROFILES_DIR.glob("*.json")):
            save_profile("Стандартный", s)
    merged = dict(DEFAULTS)
    merged.update(s)
    merged["EngineDir"] = merged.get("EngineDir") or find_engine()
    return merged


def normalize(s: dict) -> dict:
    s = dict(s)
    s["Context"] = max(4096, min(1048576, int(s.get("Context", 524288) or 0)))
    s["Threads"] = max(0, int(s.get("Threads", 0) or 0))
    s["Parallel"] = max(1, min(16, int(s.get("Parallel", 1) or 1)))
    s["Port"] = int(s.get("Port", 8080) or 8080)
    if not (1 <= s["Port"] <= 65535):
        s["Port"] = 8080
    s["Window"] = max(1, min(64, int(s.get("Window", 8) or 8)))
    s["PromptBatch"] = max(0, int(s.get("PromptBatch", 1024) or 0))
    s["BasinResident"] = max(256, int(s.get("BasinResident", 2048) or 2048))
    s["BasinCap"] = max(1, min(64, int(s.get("BasinCap", 8) or 8)))
    s["RamExpertsMib"] = int(s.get("RamExpertsMib", -1) or -1)
    s["RamReserveMib"] = max(0, int(s.get("RamReserveMib", 0) or 0))
    s["VramReserveMib"] = max(0, int(s.get("VramReserveMib", 0) or 0))
    s["VisionDevice"] = "gpu" if s.get("VisionDevice") == "gpu" else "cpu"
    s["VisionMaxTokens"] = max(0, min(16384, int(s.get("VisionMaxTokens", 0) or 0)))
    if not s.get("VisionMmproj"):
        s["VisionMmproj"] = find_mmproj(s.get("ModelPath", ""))
    if not s.get("EngineDir"):
        s["EngineDir"] = DEFAULT_ENGINE
    if s.get("BasinEnabled"):
        s["KvResident"] = False
    return s


def save_settings(s: dict) -> None:
    ensure_dirs()
    if LAUNCHER_FILE.exists():
        try:
            shutil.copyfile(LAUNCHER_FILE, LAUNCHER_FILE.with_suffix(".json.bak"))
        except OSError:
            pass
    write_json(LAUNCHER_FILE, normalize(s))


def safe_name(name: str) -> str:
    s = re.sub(r"[^\w .-]", "_", (name or "").strip(), flags=re.UNICODE)
    return s or "профиль"


def save_profile(name: str, s: dict) -> None:
    ensure_dirs()
    path = PROFILES_DIR / (safe_name(name) + ".json")
    if path.exists():
        shutil.copyfile(path, BACKUPS_DIR / f"profile-{safe_name(name)}-{time.strftime('%Y%m%d-%H%M%S')}.json")
    copy = dict(s)
    copy["LastProfile"] = name
    write_json(path, normalize(copy))


def list_profiles():
    ensure_dirs()
    return sorted(p.stem for p in PROFILES_DIR.glob("*.json"))


def load_profile(name: str) -> dict:
    return read_json(PROFILES_DIR / (safe_name(name) + ".json"), {}) or {}


# ------------------------------------------------------------------ config builder
def split_args(text: str):
    import shlex
    try:
        return shlex.split(text, posix=not IS_WINDOWS)
    except Exception:
        return text.split()


def build(s: dict, hw: dict):
    s = normalize(s)
    warnings = []
    engine = Path(s.get("EngineDir") or "")
    exe_name = "strata-poly.exe" if IS_WINDOWS else "strata-poly"
    exe = engine / "engine-poly" / exe_name
    python = engine / ".venv" / ("Scripts/python.exe" if IS_WINDOWS else "bin/python")
    server = engine / "serve" / "server.py"
    if not engine.is_dir():
        warnings.append(f"Папка движка не найдена: {engine}")
    if not exe.exists():
        warnings.append(f"Файл движка не найден: {exe}")
    if not python.exists():
        warnings.append(f"Python окружения не найден: {python}")
    if not server.exists():
        warnings.append(f"Сервер API не найден: {server}")
    model = s.get("ModelPath") or ""
    if not model or not Path(model).exists():
        warnings.append("Файл модели не найден.")
    elif "00001-of-" in Path(model).name:
        second = Path(model).with_name(Path(model).name.replace("00001-of-", "00002-of-"))
        if not second.exists():
            warnings.append("Не найден второй шард модели (…-00002-of-00002.gguf).")

    tokenizer = Path(DEFAULT_PACK) / "tokenizer"
    if not (tokenizer / "vocab.json").exists():
        tokenizer = engine / "pack" / "full" / "tokenizer"
        if not (tokenizer / "vocab.json").exists():
            warnings.append(f"Токенизатор модели не найден: {tokenizer}")

    args = ["--model", model, "--max-context", str(s["Context"])]
    if s["Threads"] > 0:
        args += ["--threads", str(s["Threads"])]
    expert = s.get("ExpertProfile") or ""
    if expert:
        if Path(expert).exists():
            args += ["--expert-profile", expert]
        else:
            warnings.append(f"Профиль экспертов не найден: {expert}")
    ple_direct = s["PleMode"] == "direct"
    if s["PleMode"] == "auto":
        ms = model_size_gb(model)
        ple_direct = hw["ram_free_gb"] < ms * 1.2
    if ple_direct:
        args.append("--ple-direct")
    if s.get("ColdQ2Lut"):
        args.append("--cold-q2-lut")
    elif s.get("ColdLut"):
        args.append("--cold-lut")
    if int(s["Window"]) != 8:
        args += ["--window", str(s["Window"])]
    if not s.get("Mtp", True):
        args.append("--no-draft")
    if int(s["PromptBatch"]) > 0 and int(s["PromptBatch"]) != 1024:
        args += ["--prompt-batch", str(s["PromptBatch"])]
    if s.get("BasinEnabled"):
        args += ["--basinkv", "--basinkv-resident", str(s["BasinResident"]),
                 "--basinkv-cap", str(s["BasinCap"]), "--basinkv-index", s["BasinIndex"],
                 "--basinkv-kv-quant", s["BasinKvQuant"]]
        if s.get("KvQuant", "fp16") != "fp16":
            warnings.append("BasinKV несовместим с --kv: квантизация KV пропущена.")
        if s.get("KvResident"):
            warnings.append("BasinKV уже держит историю в RAM; --kv-resident пропущен.")
    else:
        if s.get("KvResident"):
            args += ["--kv-resident", "1"]
        if s.get("KvQuant", "fp16") != "fp16":
            args += ["--kv", s["KvQuant"]]
    if s.get("VramPool"):
        args.append("--vram-pool")
    if int(s["VramReserveMib"]) > 0:
        args += ["--vram-reserve-mib", str(s["VramReserveMib"])]
    ram_experts = None
    if not s.get("RamExpertsAuto", True):
        ram_experts = int(s["RamExpertsMib"])
    elif int(s["RamReserveMib"]) > 0:
        free = int(hw["ram_free_gb"] * 1024) - int(s["RamReserveMib"])
        if free > 1024:
            ram_experts = free
    if ram_experts == -1:
        args += ["--ram-experts-mib", "-1"]
    elif ram_experts and ram_experts > 0:
        args += ["--ram-experts-mib", str(ram_experts)]
    for extra in split_args(s.get("ExtraArgs", "")):
        if extra.startswith("--") and extra not in KNOWN_FLAGS:
            warnings.append(f"Неизвестный аргумент движка: {extra}")
        args.append(extra)
    if s.get("BasinEnabled"):
        for bad in ("--kv", "--kv-resident", "--kv-whole"):
            if bad in args:
                warnings.append(f"BasinKV несовместим с {bad}.")

    display = s.get("DisplayName") or re.sub(r"-00001-of-.*$", "", Path(model).stem)
    cfg = {
        "exe": str(exe),
        "args": args,
        "args_written": list(args),
        "cwd": str(engine),
        "tokenizer": str(tokenizer),
        "model_name": Path(model).name.replace(".gguf", "") if model else "qwen4",
        "display_name": display,
        "arch": "qwen4exp",
        "log": str(ENGINE_LOG),
        "lib_dirs": [str(engine / ".venv" / "Lib" / "site-packages" / "nvidia" / "cu13" / "bin" / "x86_64")]
        if (engine / ".venv/Lib/site-packages/nvidia/cu13/bin/x86_64").exists() else [],
        "port": int(s["Port"]),
        "gpu": 0,
        "gpus_asked": True,
        "api_monitor": bool(s.get("ApiMonitor", True)),
        "mtp": bool(s.get("Mtp", True)),
        "parallel": int(s["Parallel"]),
        "open_browser": False,
    }
    cmd = f'{python} {server} --engine strata --config {ACTIVE_FILE} --port {s["Port"]}'
    if s.get("VisionEnabled"):
        vision_exe = engine / "engine-poly" / ("strata-vision.exe" if IS_WINDOWS else "strata-vision")
        if not vision_exe.exists():
            warnings.append(f"Энкодер зрения не найден: {vision_exe}")
        elif not s.get("VisionMmproj") or not Path(s["VisionMmproj"]).exists():
            warnings.append(f"Файл mmproj не найден: {s.get('VisionMmproj', '')}")
        else:
            v = {"exe": str(vision_exe), "mmproj": s["VisionMmproj"], "model": model,
                 "gpu": s.get("VisionDevice") == "gpu"}
            if int(s.get("VisionMaxTokens", 0) or 0) > 0:
                v["max_tokens"] = int(s["VisionMaxTokens"])
            cfg["vision"] = v
            if v["gpu"]:
                warnings.append("Зрение на GPU занимает VRAM; на 8 ГБ лучше CPU.")
    return cfg, args, warnings, cmd


def command_preview(args):
    lines, cur = [], []
    for a in args:
        if a.startswith("--"):
            if cur:
                lines.append(" ".join(cur))
            cur = [a]
        else:
            cur.append(f'"{a}"' if " " in a else a)
    if cur:
        lines.append(" ".join(cur))
    return "\n".join(lines)


# ------------------------------------------------------------------ advisor
def advise(hw: dict, s: dict):
    vram, ram = hw["vram_gb"], hw["ram_total_gb"]
    vendor = hw["gpu_vendor"]
    model = Path(s.get("ModelPath") or "").name
    arch = "qwen4" if "qwen4" in model.lower() else "unknown"
    quant_est = 35.0
    if arch == "qwen4":
        if ram < 24: q, floor = "UD-IQ2_XS", 16
        elif ram < 31.5: q, floor = "UD-Q2_K_XL / UD-Q3_K_XL", 20
        elif ram < 39.5: q, floor = "UD-Q4_K_XL / UD-Q4_K_M", 32
        elif ram < 47.5: q, floor = "UD-Q6_K_XL", 40
        else: q, floor = "UD-Q8_K_XL", 48
    else:
        q, floor = "—", 0
    ctx = 32768
    if vram >= 11: ctx = 131072
    if vram >= 15: ctx = 262144
    if vram >= 23: ctx = 524288
    kv = "fp16"
    if vram < 17: kv = "q8_0"
    if vendor == "nvidia" and arch == "qwen4" and hw.get("compute", "").startswith(("8.", "9.")):
        kv = "nvfp4"
    basin = (ctx >= 131072 and vram <= 12) or (ctx >= 262144 and vram < 23)
    basin_index, basin_quant = ("sphere", "wht_int4") if ctx >= 262144 else ("quest", "int8")
    pool = 7 <= vram <= 25
    reserve = 512 if vram < 11 else (1024 if vram < 17 else 2048)
    ple = "ram" if ram >= 48 else "direct"
    threads = max(1, int(hw["logical"] * 0.7))
    batch = 512 if vram <= 10 else (2048 if vram >= 17 else 1024)
    parallel = 1 if vram < 11 else (2 if vram < 23 else 4)
    cold2 = vram <= 10 and arch == "qwen4" and ("Q4" in q or "Q6" in q or "Q8" in q)
    extra = ["--tail-skip", "4", "--defer-rank", "4"] if vram <= 10 and vendor == "nvidia" else []
    driver_ok = None
    if vendor == "nvidia":
        try:
            driver_ok = int(str(hw.get("driver", "0")).split(".")[0]) >= 580
        except Exception:
            driver_ok = None
    notes = []
    if vram <= 10:
        notes.append("8 ГБ VRAM — минимально достаточная конфигурация; 12 ГБ+ рекомендуется.")
        notes.append("Для 512K используйте BasinKV; для скорости — UD-IQ2_XS и флаги ниже.")
    if arch == "qwen4" and ram <= 40:
        notes.append("На 32 ГБ не включайте --cold-lut и --lock-experts: PLE-шард должен остаться в кэше ОС.")
    if basin:
        notes.append("BasinKV несовместим с --kv и --kv-resident.")
    if s.get("KvResident"):
        notes.append("Контекст в RAM (--kv-resident 1): VRAM свободнее, но длинный контекст медленнее.")
    if s.get("VisionEnabled"):
        notes.append("Зрение: " + ("GPU-энкодер (быстрее, занимает VRAM)" if s.get("VisionDevice") == "gpu" else "CPU-энкодер (экономит VRAM)"))
    return {
        "quant": q, "ram_floor_gb": floor, "context": ctx, "kv": kv, "basinkv": basin,
        "basinkv_index": basin_index, "basinkv_kv_quant": basin_quant, "vram_pool": pool,
        "vram_reserve_mib": reserve, "ple": ple, "threads": threads, "prompt_batch": batch,
        "parallel": parallel, "cold_q2_lut": cold2, "extra_args": extra,
        "driver_ok": driver_ok, "notes": notes,
    }


# ------------------------------------------------------------------ process + metrics
class Runner:
    def __init__(self):
        self.proc = None
        self.lock = threading.Lock()
        self.logs = deque(maxlen=4000)
        self.seq = 0
        self.engine_pos = 0
        self.port = 8080
        self.state = "stopped"
        self.metrics = None
        self.api_rows = []
        self.started_at = 0.0
        self._stop = threading.Event()
        self._threads = []

    def _log(self, text: str, prefix: str = ""):
        line = f"{now_iso()}  {prefix}{text}"
        with self.lock:
            self.seq += 1
            self.logs.append((self.seq, line))
        try:
            with open(SERVER_LOG, "a", encoding="utf-8") as f:
                f.write(line + "\n")
        except OSError:
            pass

    def logs_since(self, after: int):
        with self.lock:
            return [{"seq": s, "line": l} for s, l in self.logs if s > after]

    def running(self):
        return self.proc is not None and self.proc.poll() is None

    def start(self, settings: dict):
        if self.running():
            return False, "already running"
        cfg, args, warnings, cmd = build(settings, Hardware().detect().as_dict())
        engine = Path(settings["EngineDir"])
        exe_name = "strata-poly.exe" if IS_WINDOWS else "strata-poly"
        exe = engine / "engine-poly" / exe_name
        python = engine / ".venv" / ("Scripts/python.exe" if IS_WINDOWS else "bin/python")
        server = engine / "serve" / "server.py"
        if not (exe.exists() and python.exists() and server.exists()):
            return False, "Не найдены движок/Python/server.py. Проверьте папку движка."
        if not MOCK and (not settings.get("ModelPath") or not Path(settings["ModelPath"]).exists()):
            return False, "Файл модели не найден."
        if port_busy(int(settings["Port"])):
            return False, f"Порт {settings['Port']} уже занят."
        ensure_dirs()
        backup_file(ACTIVE_FILE)
        write_json(ACTIVE_FILE, cfg)
        backup_file(LAUNCHER_FILE, "launcher")
        save_settings(settings)
        self.port = int(settings["Port"])
        self.state = "starting"
        self.started_at = time.time()
        self._stop.clear()
        env = os.environ.copy()
        env.update({"PYTHONUNBUFFERED": "1", "PYTHONIOENCODING": "utf-8", "PYTHONUTF8": "1"})
        flags = 0
        kwargs = {}
        if IS_WINDOWS:
            flags = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
        else:
            kwargs["start_new_session"] = True
        self._log("=== Запуск " + now_iso() + " ===")
        self._log(f"Команда: {cmd}")
        try:
            if MOCK:
                cmd_args = [str(python), str(server), "--engine", "mock", "--port", str(self.port)]
            else:
                cmd_args = [str(python), str(server), "--engine", "strata", "--config", str(ACTIVE_FILE),
                            "--port", str(self.port)]
            self.proc = subprocess.Popen(
                cmd_args,
                cwd=str(engine), env=env, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                text=True, encoding="utf-8", errors="replace", creationflags=flags, **kwargs)
        except Exception as e:
            self.state = "failed"
            self._log(f"ОШИБКА запуска: {e}")
            return False, str(e)
        self._assign_job()
        self._start_thread(self._pump, self.proc.stdout, "")
        self._start_thread(self._pump, self.proc.stderr, "")
        self._start_thread(self._tail_engine)
        self._start_thread(self._poll)
        self._log("Процесс запущен, ожидание загрузки модели…")
        return True, ""

    def _assign_job(self):
        if not IS_WINDOWS or not self.proc:
            return
        try:
            class BASIC(ctypes.Structure):
                _fields_ = [("PerProcessUserTimeLimit", ctypes.c_int64), ("PerJobUserTimeLimit", ctypes.c_int64),
                            ("LimitFlags", ctypes.c_uint32), ("MinimumWorkingSetSize", ctypes.c_size_t),
                            ("MaximumWorkingSetSize", ctypes.c_size_t), ("ActiveProcessLimit", ctypes.c_uint32),
                            ("Affinity", ctypes.c_size_t), ("PriorityClass", ctypes.c_uint32),
                            ("SchedulingClass", ctypes.c_uint32)]
            class IO(ctypes.Structure):
                _fields_ = [("ReadOperationCount", ctypes.c_uint64), ("WriteOperationCount", ctypes.c_uint64),
                            ("OtherOperationCount", ctypes.c_uint64), ("ReadTransferCount", ctypes.c_uint64),
                            ("WriteTransferCount", ctypes.c_uint64), ("OtherTransferCount", ctypes.c_uint64)]
            class EXT(ctypes.Structure):
                _fields_ = [("BasicLimitInformation", BASIC), ("IoInfo", IO),
                            ("ProcessMemoryLimit", ctypes.c_size_t), ("JobMemoryLimit", ctypes.c_size_t),
                            ("PeakProcessMemoryUsed", ctypes.c_size_t), ("PeakJobMemoryUsed", ctypes.c_size_t)]
            k32 = ctypes.windll.kernel32
            job = k32.CreateJobObjectW(None, None)
            info = EXT()
            info.BasicLimitInformation.LimitFlags = 0x2000
            k32.SetInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info))
            k32.AssignProcessToJobObject(job, int(self.proc._handle))
        except Exception:
            pass

    def _start_thread(self, fn, *args):
        t = threading.Thread(target=fn, args=args, daemon=True)
        t.start()
        self._threads.append(t)

    def _pump(self, stream, prefix):
        try:
            for line in stream:
                if line:
                    self._log(line.rstrip("\r\n"), prefix)
        except Exception:
            pass

    def _tail_engine(self):
        last = 0
        while not self._stop.is_set():
            try:
                if ENGINE_LOG.exists():
                    with open(ENGINE_LOG, "r", encoding="utf-8", errors="replace") as f:
                        f.seek(last)
                        data = f.read()
                        last = f.tell()
                        for line in data.splitlines():
                            if line.strip():
                                self._log(line, "движок │ ")
            except Exception:
                pass
            time.sleep(0.5)

    def _poll(self):
        base = f"http://127.0.0.1:{self.port}"
        while not self._stop.is_set():
            if not self.running():
                if self.state not in ("stopping", "stopped"):
                    self.state = "failed"
                    self._log("Сервер завершился неожиданно.")
                break
            health = http_get(base + "/health", 1.0)
            metrics = http_get(base + "/metrics", 2.0) if health else None
            rows = http_get(base + "/api/requests", 2.0) if health else None
            self.metrics = parse_metrics(health, metrics)
            if rows:
                try:
                    data = json.loads(rows)
                    self.api_rows = data.get("requests", data if isinstance(data, list) else [])
                except Exception:
                    pass
            if self.metrics.get("loaded"):
                self.state = "running"
            time.sleep(1.0)

    def stop(self):
        self.state = "stopping"
        self._stop.set()
        proc = self.proc
        if proc and proc.poll() is None:
            self._log("Остановка сервера и движка…")
            if IS_WINDOWS:
                subprocess.run(["taskkill", "/PID", str(proc.pid), "/T", "/F"],
                               capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
            else:
                try:
                    os.killpg(os.getpgid(proc.pid), signal.SIGTERM)
                except Exception:
                    try:
                        proc.terminate()
                    except Exception:
                        pass
                try:
                    proc.wait(timeout=8)
                except Exception:
                    try:
                        os.killpg(os.getpgid(proc.pid), signal.SIGKILL)
                    except Exception:
                        pass
        self.proc = None
        self.state = "stopped"
        self.metrics = None
        self._log("Сервер и движок остановлены.")

    def state_dict(self):
        return {"running": self.running(), "state": self.state,
                "port": self.port, "metrics": self.metrics, "requests": self.api_rows[-20:]}


def port_busy(port: int) -> bool:
    import socket
    s = socket.socket()
    s.settimeout(0.3)
    try:
        return s.connect_ex(("127.0.0.1", port)) == 0
    finally:
        s.close()


def http_get(url: str, timeout: float):
    try:
        req = urllib.request.Request(url)
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.read().decode("utf-8", "replace")
    except Exception:
        return None


def _num(d, key, default=0):
    try:
        return float(d.get(key, default))
    except Exception:
        return default


def parse_metrics(health, metrics):
    out = {"server_up": bool(health), "loaded": False, "state": "Сервер не запущен",
           "tok_s": 0, "prefill": 0, "mtp_pct": None, "ram_used_gb": 0, "ram_total_gb": 0,
           "vram_used_gb": 0, "vram_total_gb": 0, "gpu_util": 0, "disk_read": 0, "disk_write": 0,
           "requests": 0, "prompt_tokens": 0, "output_tokens": 0, "context": 0, "queue": 0,
           "last": "", "history": [], "api_monitor": False, "model": "", "cpu": 0}
    try:
        h = json.loads(health) if health else {}
        out["loaded"] = bool(h.get("loaded"))
        out["model"] = h.get("model", "")
        out["context"] = int(h.get("max_context", 0) or 0)
        out["api_monitor"] = bool(h.get("api_monitor"))
    except Exception:
        pass
    if not metrics:
        out["state"] = "Загрузка модели…" if health else out["state"]
        return out
    try:
        m = json.loads(metrics)
        live = m.get("live", {})
        hw = m.get("hardware", {})
        totals = m.get("totals", {})
        state = live.get("state", "idle")
        out["state"] = {"generating": "Генерация", "reading": "Чтение промпта",
                        "unloaded": "Модель выгружена"}.get(state, "Готова")
        out["tok_s"] = _num(live, "tok_s")
        out["prefill"] = _num(live, "prefill_tok_s_mean")
        out["prompt_tokens"] = int(_num(live, "prompt_tokens"))
        out["output_tokens"] = int(_num(live, "generated"))
        out["queue"] = int(_num(live, "queued"))
        out["requests"] = int(_num(totals, "requests"))
        offered = _num(totals, "drafts_offered")
        accepted = _num(totals, "drafts_accepted")
        out["mtp_pct"] = round(100.0 * accepted / offered, 1) if offered else None
        out["ram_used_gb"] = round(_num(hw, "ram_used") / 1024 ** 3, 2)
        out["ram_total_gb"] = round(_num(hw, "ram_total") / 1024 ** 3, 2)
        out["vram_used_gb"] = round(_num(hw, "gpu_mem_used") / 1024 ** 3, 2)
        out["vram_total_gb"] = round(_num(hw, "gpu_mem_total") / 1024 ** 3, 2)
        out["gpu_util"] = _num(hw, "gpu_util")
        out["cpu"] = _num(hw, "cpu")
        out["disk_read"] = _num(hw, "disk_read_mb")
        out["disk_write"] = _num(hw, "disk_write_mb")
        hist = m.get("history", {}).get("tok_s", [])
        out["history"] = [float(x or 0) for x in hist[-60:]]
        reqs = m.get("requests", [])
        if reqs:
            r0 = reqs[0]
            out["last"] = (f"промпт {int(_num(r0,'prompt_tokens'))} · выход {int(_num(r0,'output_tokens'))} · "
                           f"{_num(r0,'duration_s'):.1f} с · {_num(r0,'decode_tok_s'):.1f} ток/с")
    except Exception:
        pass
    return out


RUNNER = Runner()
HW = Hardware().detect()
SETTINGS = load_settings()
MODELS = scan_models(HW.model_root)


# ------------------------------------------------------------------ http ui
class Handler(BaseHTTPRequestHandler):
    server_version = "PolyStrataWeb/" + APP_VERSION

    def log_message(self, fmt, *args):
        pass

    def _send(self, code, body, ctype="application/json; charset=utf-8"):
        data = body.encode("utf-8") if isinstance(body, str) else body
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(data)

    def _json(self, obj, code=200):
        self._send(code, json.dumps(obj, ensure_ascii=False))

    def do_GET(self):
        path = self.path.split("?")[0]
        if path in ("/", "/index.html"):
            self._send(200, (Path(__file__).parent / "ui.html").read_bytes(), "text/html; charset=utf-8")
            return
        if path == "/api/state":
            global SETTINGS
            s = normalize(SETTINGS)
            cfg, args, warnings, cmd = build(s, HW.as_dict())
            self._json({
                "version": APP_VERSION, "settings": s, "hardware": HW.as_dict(),
                "advisor": advise(HW.as_dict(), s), "profiles": list_profiles(),
                "models": MODELS,
                "runner": RUNNER.state_dict(), "command": cmd, "args": args,
                "arg_preview": command_preview(args), "warnings": warnings,
                "paths": {"app": str(ROOT), "active": str(ACTIVE_FILE), "logs": str(LOGS_DIR)},
            })
            return
        if path == "/api/logs":
            try:
                after = int(self.path.split("after=")[1].split("&")[0]) if "after=" in self.path else 0
            except Exception:
                after = 0
            self._json({"lines": RUNNER.logs_since(after)})
            return
        if path == "/api/active":
            self._json(read_json(ACTIVE_FILE, {}) or {})
            return
        self._send(404, "not found", "text/plain")

    def do_POST(self):
        global SETTINGS
        path = self.path.split("?")[0]
        length = int(self.headers.get("Content-Length", 0) or 0)
        body = self.rfile.read(length).decode("utf-8") if length else "{}"
        try:
            data = json.loads(body or "{}")
        except Exception:
            data = {}
        if path == "/api/settings":
            SETTINGS = normalize({**SETTINGS, **(data.get("settings") or data)})
            save_settings(SETTINGS)
            self._json({"ok": True, "settings": SETTINGS})
            return
        if path == "/api/start":
            SETTINGS = normalize({**SETTINGS, **(data.get("settings") or {})})
            save_settings(SETTINGS)
            ok, err = RUNNER.start(SETTINGS)
            self._json({"ok": ok, "error": err})
            return
        if path == "/api/stop":
            threading.Thread(target=RUNNER.stop, daemon=True).start()
            self._json({"ok": True})
            return
        if path == "/api/restart":
            def restart():
                RUNNER.stop()
                time.sleep(0.5)
                RUNNER.start(SETTINGS)
            threading.Thread(target=restart, daemon=True).start()
            self._json({"ok": True})
            return
        if path == "/api/profile/save":
            name = (data.get("name") or "").strip()
            if not name:
                self._json({"ok": False, "error": "Укажите имя профиля."})
                return
            SETTINGS = normalize(data.get("settings", SETTINGS))
            SETTINGS["LastProfile"] = name
            save_profile(name, SETTINGS)
            save_settings(SETTINGS)
            self._json({"ok": True, "profiles": list_profiles()})
            return
        if path == "/api/profile/load":
            name = data.get("name") or ""
            p = load_profile(name)
            if not p:
                self._json({"ok": False, "error": "Профиль не найден."})
                return
            SETTINGS = normalize(p)
            save_settings(SETTINGS)
            self._json({"ok": True, "settings": SETTINGS})
            return
        if path == "/api/profile/delete":
            name = data.get("name") or ""
            try:
                (PROFILES_DIR / (safe_name(name) + ".json")).unlink()
                self._json({"ok": True, "profiles": list_profiles()})
            except Exception as e:
                self._json({"ok": False, "error": str(e)})
            return
        if path == "/api/test":
            prompt = (data.get("prompt") or "Ответь одним коротким предложением по-русски.").strip()
            max_tokens = int(data.get("max_tokens", 96) or 96)
            image = data.get("image") or ""
            content = prompt
            if image:
                content = [{"type": "text", "text": prompt},
                           {"type": "image_url", "image_url": {"url": image}}]
            payload_obj = {"messages": [{"role": "user", "content": content}],
                           "max_tokens": max_tokens, "temperature": 0.2, "stream": False}
            if data.get("tools"):
                payload_obj["tools"] = [{
                    "type": "function",
                    "function": {
                        "name": "get_weather",
                        "description": "Get the current weather for a city",
                        "parameters": {"type": "object",
                                       "properties": {"city": {"type": "string", "description": "City name"}},
                                       "required": ["city"]}}}]
                payload_obj["tool_choice"] = "auto"
            payload = json.dumps(payload_obj).encode()
            url = f"http://127.0.0.1:{RUNNER.port}/v1/chat/completions"
            t0 = time.time()
            try:
                req = urllib.request.Request(url, data=payload, headers={"Content-Type": "application/json"})
                with urllib.request.urlopen(req, timeout=900) as r:
                    ans = json.loads(r.read().decode("utf-8", "replace"))
                msg = ans.get("choices", [{}])[0].get("message", {})
                content_out = msg.get("content") or msg.get("reasoning_content") or ""
                tool_calls = msg.get("tool_calls") or []
                usage = ans.get("usage", {})
                timings = ans.get("timings", {})
                self._json({"ok": True, "content": content_out, "tool_calls": tool_calls,
                            "seconds": round(time.time() - t0, 1),
                            "prompt_tokens": usage.get("prompt_tokens"),
                            "completion_tokens": usage.get("completion_tokens"),
                            "tok_s": timings.get("predicted_per_second")})
            except Exception as e:
                self._json({"ok": False, "error": str(e)})
            return
        self._json({"ok": False, "error": "unknown endpoint"}, 404)


def main():
    ap = argparse.ArgumentParser(description="PolyStrata Web Launcher")
    ap.add_argument("--ui-port", type=int, default=8099)
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--no-browser", action="store_true")
    ap.add_argument("--model-root", default=str(MODELS_ROOT))
    args = ap.parse_args()
    global HW, SETTINGS
    if args.model_root:
        HW.model_root = args.model_root
        HW = HW.detect()
    SETTINGS = load_settings()
    srv = ThreadingHTTPServer((args.host, args.ui_port), Handler)
    url = f"http://{args.host}:{args.ui_port}/"
    print(f"PolyStrata Web Launcher {APP_VERSION}: {url}")
    if not args.no_browser:
        threading.Timer(0.8, lambda: webbrowser.open(url)).start()
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        RUNNER.stop()
        srv.server_close()


if __name__ == "__main__":
    main()
