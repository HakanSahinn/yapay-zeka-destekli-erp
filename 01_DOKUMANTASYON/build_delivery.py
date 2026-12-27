"""Create and verify a source-only ERP delivery ZIP using an explicit file policy."""
import hashlib
import json
import re
import stat
from datetime import datetime, timezone
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
DIRECTORIES = {".github", ".agents", "01_DOKUMANTASYON", "02_VERITABANI", "03_BACKEND_SOURCE_CODE",
               "04_AI_MODULE", "05_DEV_ENVIRONMENT", "06_FRONTEND"}
ROOT_FILES = {"README.md", "AGENTS.md", ".gitignore", ".gitattributes"}
# .gitignore ile aynı: yalnızca geliştirme bilgisayarında durur.
LOCAL_ONLY = {"01_DOKUMANTASYON/Juri_Prova_Rehberi.md",
              "01_DOKUMANTASYON/Gelistirme_Kayitlari/Rota_ERP_Proje_Inceleme_Raporu.pdf"}
ARCHIVE = "01_DOKUMANTASYON/Gelistirme_Kayitlari/"
SKIP = {".local", ".venv", "node_modules", "bin", "obj", "dist", "__pycache__",
        ".git", ".vs", ".idea"}
EXTENSIONS = {".md", ".cs", ".csproj", ".sln", ".props", ".py", ".ps1", ".sql",
              ".ts", ".tsx", ".mjs", ".css", ".html", ".yml", ".editorconfig"}
EXACT = {"04_AI_MODULE/requirements.txt", "04_AI_MODULE/requirements.in", "04_AI_MODULE/experiments/requirements.txt",
         "06_FRONTEND/package.json", "06_FRONTEND/package-lock.json", "06_FRONTEND/tsconfig.json",
         "05_DEV_ENVIRONMENT/runtime-lock.json", "03_BACKEND_SOURCE_CODE/dotnet-tools.json"}
ARTIFACTS = {f"04_AI_MODULE/artifacts/{name}.json" for name in
             ("Phase3_Evaluation", "Phase4_Evaluation", "Phase8_Evaluation", "Mrp_E2E_Result", "Experiment_Results")}
EXACT |= {"01_DOKUMANTASYON/OpenApi.v1.json", "01_DOKUMANTASYON/Api_Examples.http"}
EXACT |= {"03_BACKEND_SOURCE_CODE/"+name+"/packages.lock.json" for name in ("ERP.Entities","ERP.DataAccess","ERP.Business","ERP.WebAPI","ERP.IntegrationChecks","ERP.MrpChecks")}
# Ön dosyanın (Bitirme Projesi.pdf, s. 2) istediği teslim dosyaları; biri eksikse paket üretilmez.
REQUIRED_DELIVERABLES = {"01_DOKUMANTASYON/SRS_Gereksinim_Dokumani.pdf", "01_DOKUMANTASYON/UML_ve_ER_Diyagramlari.pdf",
                         "02_VERITABANI/Database_Design_and_Scripts.sql", "03_BACKEND_SOURCE_CODE/ERP.sln",
                         "04_AI_MODULE/Demand_Forecasting.py", "04_AI_MODULE/Model_Performans_Raporu.pdf"}
EXACT |= REQUIRED_DELIVERABLES | {"01_DOKUMANTASYON/Rota_ERP_Juri_Sunumu.pdf", "01_DOKUMANTASYON/Bitirme_Projesi_Teknik_Raporu.pdf",
                                  "01_DOKUMANTASYON/Ilerleme_Raporu.pdf",
                                  "01_DOKUMANTASYON/Ekranlar/deney-yontemler.svg", "01_DOKUMANTASYON/Ekranlar/deney-hata-turu.svg",
                                  "01_DOKUMANTASYON/Ekranlar/deney-hata-sunum.svg",
                                  "01_DOKUMANTASYON/Ekranlar/gercek-tahmin.svg", "06_FRONTEND/components.json"}
EXACT |= {f"01_DOKUMANTASYON/Ekranlar/{name}.png" for name in ("pano", "ekstre", "ikmal", "bildirim", "ssms-diyagram")}
EXACT |= {f"06_FRONTEND/src/assets/fonts/{name}" for name in ("public-sans-latin.woff2", "public-sans-latin-ext.woff2", "OFL.txt")}
DOCS = ["README.md", "AGENTS.md", *(f"01_DOKUMANTASYON/{name}.md" for name in (
    "Duzeltme_Raporu", "Juri_Teslim_Kabul", "System_Design", "API_Integration_Guide", "Professionalization_Runbook",
    "Frontend_Integration_Guide", "Delivery_Guide", "Technical_Summary"))]


def candidates(directory):
    for path in sorted(directory.iterdir()):
        attributes = getattr(path.lstat(), "st_file_attributes", 0)
        if path.is_symlink() or attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT or path.name in SKIP:
            continue
        if path.is_dir():
            yield from candidates(path)
        elif path.is_file():
            relative = path.relative_to(ROOT).as_posix()
            if relative in LOCAL_ONLY:
                continue
            if (relative in EXACT | ARTIFACTS or relative.startswith(ARCHIVE)
                    or path.suffix in EXTENSIONS or path.name in EXTENSIONS):
                yield path


def validate_documents(files):
    """Belgelerdeki her yerel bağlantının paketteki bir dosyaya ya da klasöre gittiğini denetler."""
    for name in DOCS:
        if len(files[name].strip()) < 100:
            raise RuntimeError(f"Incomplete document: {name}")
    for name, data in files.items():
        if not name.endswith(".md"):
            continue
        for target in re.findall(r"\]\(([^)]+)\)", data.decode("utf-8-sig")):
            if target.startswith(("https://", "http://", "#")):
                continue
            destination = ((ROOT / name).parent / target.split("#")[0]).resolve()
            relative = destination.relative_to(ROOT).as_posix() if destination.is_relative_to(ROOT) else None
            if relative is None or not (relative in files or any(item.startswith(relative + "/") for item in files)):
                raise RuntimeError(f"Missing local document link: {name}: {target}")


def local_secrets():
    """Bu bilgisayardaki parola ve anahtarlar; değerleri yazdırılmaz, yalnızca pakette aranır."""
    config = ROOT / ".local/development.json"
    if not config.is_file():
        return []
    def values(node, name=""):
        if isinstance(node, dict):
            for key, value in node.items():
                yield from values(value, key)
        elif isinstance(node, str) and len(node) >= 16 and re.search("password|secret|key", name, re.I):
            yield node.encode()
    return list(values(json.loads(config.read_text(encoding="utf-8-sig"))))


def main():
    secrets = local_secrets()
    paths = [ROOT / name for name in sorted(ROOT_FILES)]
    for directory in sorted(DIRECTORIES):
        paths.extend(candidates(ROOT / directory))
    if any(not path.is_file() or path.is_symlink() for path in paths):
        raise RuntimeError("Missing or linked root delivery file")
    files = {}
    for path in paths:
        relative = path.relative_to(ROOT).as_posix()
        data = path.read_bytes()
        if re.search(rb"(?m)^-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----\r?$", data):
            raise RuntimeError(f"Private-key marker in selected source file: {relative}")
        if any(secret in data for secret in secrets):
            raise RuntimeError(f"Local secret in selected source file: {relative}")
        files[relative] = data
    required = REQUIRED_DELIVERABLES | {"06_FRONTEND/package-lock.json", "04_AI_MODULE/requirements.txt",
                "03_BACKEND_SOURCE_CODE/dotnet-tools.json"}
    if not required.issubset(files):
        raise RuntimeError("Required reproducibility files missing")
    validate_documents(files)
    manifest = {"schema_version": 1, "created_at_utc": datetime.now(timezone.utc).isoformat(),
                "kind": "source-only; dependencies, secrets and database backups excluded",
                "files": {name: {"sha256": hashlib.sha256(data).hexdigest(), "bytes": len(data)}
                          for name, data in sorted(files.items())}}
    output = ROOT / ".local" / "deliveries"
    output.mkdir(parents=True, exist_ok=True)
    name = "RotaERP-source-" + datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    archive = output / (name + ".zip")
    with ZipFile(archive, "x", ZIP_DEFLATED) as bundle:
        for relative, data in sorted(files.items()):
            bundle.writestr(relative, data)
        bundle.writestr("DELIVERY_MANIFEST.json", json.dumps(manifest, ensure_ascii=False, indent=2))
    with ZipFile(archive) as bundle:
        if bundle.testzip() is not None or len(bundle.namelist()) != len(files) + 1:
            raise RuntimeError("Invalid ZIP structure")
        for relative, metadata in manifest["files"].items():
            if hashlib.sha256(bundle.read(relative)).hexdigest() != metadata["sha256"]:
                raise RuntimeError(f"Archive hash mismatch: {relative}")
        for relative in bundle.namelist():
            if any(part in SKIP for part in Path(relative).parts):
                raise RuntimeError("Excluded directory in archive")
    manifest["archive_sha256"] = hashlib.sha256(archive.read_bytes()).hexdigest()
    manifest["archive_name"] = archive.name
    manifest_path = output / (name + ".manifest.json")
    with manifest_path.open("x", encoding="utf-8") as stream:
        json.dump(manifest, stream, ensure_ascii=False, indent=2)
    (output / "latest.json").write_text(json.dumps({"archive": str(archive),
        "manifest": str(manifest_path), "source_files": len(files)}, indent=2), encoding="utf-8")
    print(f"Verified {len(files)} source files and local document links. ZIP: {archive}")


if __name__ == "__main__":
    main()
