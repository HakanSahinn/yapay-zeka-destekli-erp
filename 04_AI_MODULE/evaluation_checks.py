"""Reproducible synthetic evaluation artifact; uses no database or customer data."""
import csv
import json
import subprocess
import sys
import tempfile
from datetime import date
from pathlib import Path
from seed_synthetic_data import synthetic_history

ROOT = Path(__file__).resolve().parent
TENANT = "00000000-0000-0000-0000-000000000001"
AS_OF = date(2026, 11, 20)

with tempfile.TemporaryDirectory(prefix="erp-phase8-") as directory:
    source, output = Path(directory) / "history.csv", Path(directory) / "report.json"
    with source.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(["tenant_id", "product_id", "date", "quantity"])
        for i, series in enumerate(synthetic_history(AS_OF), 1):
            for day, value in series.items():
                writer.writerow([TENANT, f"00000000-0000-0000-0000-{i+1:012d}", day.isoformat(), value])
    command = [sys.executable, str(ROOT / "evaluate_history.py"), "--input", str(source),
               "--tenant", TENANT, "--as-of", AS_OF.isoformat(), "--source", "synthetic",
               "--windows", "3", "--output", str(output)]
    subprocess.run(command, check=True)
    report = json.loads(output.read_text(encoding="utf-8"))
    if report["source"] != "synthetic" or len(report["products"]) != 3:
        raise RuntimeError("Unexpected evaluation artifact")
    if not all(len(value["folds"]) == 3 for value in report["products"].values()):
        raise RuntimeError("Missing outer windows")
    retry = subprocess.run(command, capture_output=True, text=True)
    if retry.returncode == 0 or "Output already exists" not in retry.stderr:
        raise RuntimeError("Existing report protection failed")
    (ROOT / "artifacts" / "Phase8_Evaluation.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False), encoding="utf-8")
print("Phase 8 synthetic rolling evaluation: 3 products x 3 outer windows; overwrite protection passed")
