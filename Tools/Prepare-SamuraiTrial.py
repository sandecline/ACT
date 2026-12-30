"""从用户提供的指定版本原包取出角色及引用，保留原始资源和 Unity 元数据。"""

import hashlib
import io
from pathlib import Path
import re
import tarfile
import zipfile


ROOT = Path(__file__).resolve().parents[1]
ORIGINAL = ROOT / "UserSettings/G4a/LowPolySamuraiTrialPack_v1.1.1.zip"
SHA256 = "2fddb4e83ddfb0a72068f852be4d59cde4ec7ab021b312e87a1eaf1e198f2909"
PACKAGE = "LowPolySamuraiTrialPack/Unity/LowPolySamuraiTrialPack_Unity.unitypackage"
PREFIX = "Assets/Oedo TIME!/SamuraiFreeModel"
FILES = {
    "Animations/AC_Samurai_DrawSword.controller",
    "Animations/AC_Samurai_Run.controller",
    "Animations/SamuraiFreeModel_AllBones.mask",
    "Animations/SamuraiFreeModel_Animations.fbx",
    "Documentation/ReadMe.txt",
    "Materials/M_Samurai.mat",
    "Models/SamuraiFreeModel_Unity.fbx",
    "Prefabs/SamuraiFreeModel.prefab",
    "Prefabs/SamuraiFreeModel_Katana.prefab",
    "Textures/T_Samurai_BaseColor.png",
    "Textures/T_Samurai_Normal.png",
}


def collect_assets():
    raw = ORIGINAL.read_bytes()
    if hashlib.sha256(raw).hexdigest() != SHA256:
        raise ValueError("原包版本或摘要不一致，请先核对来源和授权。")
    with zipfile.ZipFile(io.BytesIO(raw)) as archive:
        package = archive.read(PACKAGE)
    wanted = {PREFIX} | {f"{PREFIX}/{f}" for f in FILES}
    wanted.update(f"{PREFIX}/{f.split('/')[0]}" for f in FILES)
    entries = {}
    with tarfile.open(fileobj=io.BytesIO(package), mode="r:gz") as source:
        for entry in source:
            if not entry.isfile() or not re.fullmatch(r"[a-f0-9]{32}/pathname", entry.name):
                continue
            name = source.extractfile(entry).read().decode("utf-8-sig")
            if name not in wanted:
                continue
            guid = entry.name.split("/")[0]
            metadata = source.extractfile(guid + "/asset.meta").read()
            if f"guid: {guid}" not in metadata.decode("utf-8-sig"):
                raise ValueError(f"资源标识不匹配 {name}")
            entries[name + ".meta"] = metadata
            if Path(name).suffix:
                entries[name] = source.extractfile(guid + "/asset").read()
    if not all(f + ".meta" in entries for f in wanted) or len(entries) != len(wanted) + len(FILES):
        raise ValueError("原包条目不完整。")
    return entries


def main():
    # 暂存目录不参与 Unity 导入，由 Editor 再核对路径和 GUID，已有项目资源不覆盖。
    entries = collect_assets()
    staging = ROOT / "UserSettings/G4a/Staging"
    if staging.exists():
        if any(not (staging / f).is_file() or (staging / f).read_bytes() != data for f, data in entries.items()):
            raise FileExistsError("暂存目录已有不同文件，未覆盖。")
    else:
        for name, data in entries.items():
            target = staging / name
            target.parent.mkdir(parents=True, exist_ok=True)
            with target.open("xb") as output:
                output.write(data)
    print(f"已核对 {len(FILES)} 个文件及 {len(entries) - len(FILES)} 个原始 .meta。")


if __name__ == "__main__":
    main()
