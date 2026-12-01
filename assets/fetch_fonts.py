"""Downloads the three fonts at build time (they are not stored in the repository).

All three are from the Google Fonts repository and use the SIL Open Font License 1.1:
  Pirata One (titles), Alegreya Sans Medium (body text), Pixelify Sans (the speech bubble).
The files are pinned to one commit and checked with SHA-256, so the build always gets exactly these bytes.
The license texts are built into the program next to the fonts.
"""
import hashlib
import os
import urllib.request

COMMIT = "5026800714d07231937d92eb4cceabf06e05d74e"
BASE = f"https://raw.githubusercontent.com/google/fonts/{COMMIT}/ofl/"
# local name: (path in the Google Fonts repository, SHA-256)
FILES = {
    "PirataOne-Regular.ttf": ("pirataone/PirataOne-Regular.ttf", "5347a2e155589ecf667d4b766613c8ee003edde9f83717fd24c09599a4b1ecc0"),
    "PirataOne-OFL.txt": ("pirataone/OFL.txt", "e8ad3f3de5baeff6bac6e711d8c406e0a6b8a61d2944741532d8965d893a2681"),
    "AlegreyaSans-Medium.ttf": ("alegreyasans/AlegreyaSans-Medium.ttf", "4b89fe7804fd1485ec2757795a53ffdb66e1206dd56f844c2d72b3c944815b43"),
    "AlegreyaSans-OFL.txt": ("alegreyasans/OFL.txt", "0677891e6a143f297350d260ad766ad33bfc18ed5fa4f213acf648d6b597ec1a"),
    "PixelifySans.ttf": ("pixelifysans/PixelifySans%5Bwght%5D.ttf", "9ba86cd010a4de309d263ceff8e8044092c9db7efda869620cb9ff1c4389e8a5"),
    "PixelifySans-OFL.txt": ("pixelifysans/OFL.txt", "b66ba46f511a851ab09998b5a5a9fdbb102545a3864cb993095e1745996873a7"),
}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fonts")


def _sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def fetch() -> None:
    os.makedirs(OUT, exist_ok=True)
    for name, (source, expected) in FILES.items():
        path = os.path.join(OUT, name)
        if os.path.exists(path):
            with open(path, "rb") as f:
                if _sha256(f.read()) == expected:
                    continue
        with urllib.request.urlopen(BASE + source, timeout=60) as response:
            data = response.read()
        if _sha256(data) != expected:
            raise SystemExit(f"{name}: checksum does not match. Build stopped.")
        with open(path, "wb") as f:
            f.write(data)


if __name__ == "__main__":
    fetch()
