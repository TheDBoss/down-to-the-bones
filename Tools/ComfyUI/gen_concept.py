"""Gera imagens de concept no ComfyUI local (FLUX.1 schnell) pela API.

Uso (ComfyUI rodando em 127.0.0.1:8188):
  python Tools/ComfyUI/gen_concept.py --prompts Tools/ComfyUI/prompts.json --out _work/concept2d
Cada entrada de prompts.json: {"name": "...", "prompt": "...", "seeds": [1, 2], "w": 1024, "h": 1024}
O estilo comum (STYLE) é somado a todo prompt: é ele que mantém a identidade entre os assets.
"""
import argparse
import json
import time
import urllib.request
from pathlib import Path

ASSET = ("single object centered, full view, flat even neutral lighting, no cast shadows, "
         "no baked shading, plain light grey background, no text")
STYLES = {
    # Hipótese A: estilizado pintado à mão, formas exageradas, cores vivas porém escuras
    "A": "stylized hand-painted 3D game art, painterly brush texture, chunky exaggerated shapes, "
         "dark fantasy but friendly, cool muted base colors with vibrant warm accents, clean strong silhouette",
    # Hipótese B: "mobile premium", semirrealista estilizado, materiais com desgaste, menos saturado
    "B": "stylized semi-realistic 3D game art, detailed worn materials, soft PBR textures, grounded proportions, "
         "gritty but readable dark medieval fantasy, desaturated palette with small colored accents",
    # Hipótese C: dark fantasy adulto, pintado, sombrio (após o Luiz achar A e B infantis)
    "C": "dark fantasy 3D game art, grim and gritty, painterly textures with weathered worn details, "
         "realistic proportions, desaturated muted palette of cold greys, dark browns and deep blues, "
         "small accents of ember orange and sickly green, ominous, mature, not cartoon, not chibi",
    # Hipótese D: igual à C, mas com contraste dramático e traço de concept art
    "D": "dark gothic fantasy concept art rendered as a 3D game, heavy chiaroscuro, deep black shadows, "
         "painterly brushwork, gritty textures, realistic proportions, desaturated with blood red and ember accents, "
         "mature, not cartoon, not chibi",
    # Rodada 3 (referências do Luiz: horror sujo, ruína grandiosa e mangá sombrio). Descrevem traços, não obras.
    # E: tinta pesada, hachura, quase monocromático
    "E": "grim dark fantasy, heavy black ink linework and dense crosshatching rendered on 3D forms, "
         "near-monochrome sepia and ash grey with dried blood red accents, brutal heavy armor, scarred and battered, "
         "harsh contrast, mature, not cartoon, not chibi",
    # F: horror sujo e cru, pintura áspera, ocre doente
    "F": "bleak grotesque dark fantasy horror, crude rough oil paint texture, filthy rusted and rotten materials, "
         "sickly ochre, mud brown and bruised purple palette, dim oppressive mood, unsettling, low fidelity but deliberate, "
         "mature, not cartoon, not chibi",
    # G: ruína grandiosa, melancólica, dourado apagado
    "G": "melancholic dark fantasy of a fallen kingdom, painterly realism, ornate but decayed medieval craftsmanship, "
         "faded gold, weathered stone grey and deep shadow, solemn epic mood, worn and ancient, "
         "mature, not cartoon, not chibi",
    # H: mistura aprovada pelo Luiz (2026-12-15): formas e materiais da G com o traço e o vermelho da E
    "H": "dark fantasy game art, painterly realism with bold black ink linework and crosshatched shadows, "
         "ornate but decayed medieval craftsmanship, desaturated cold stone grey and faded gold palette "
         "with dried blood red accents, harsh contrast, grim mature mood, not cartoon, not chibi",
}
STYLE = STYLES["A"] + ", " + ASSET
# Luz neutra e sem sombra: a imagem vira malha e textura 3D, e a textura não pode ter luz embutida.


def api(port, path, data=None):
    payload = json.dumps(data).encode() if data is not None else None
    req = urllib.request.Request(f"http://127.0.0.1:{port}/{path}", payload,
                                 {"Content-Type": "application/json"} if payload else {})
    with urllib.request.urlopen(req, timeout=600) as r:
        body = r.read()
    return json.loads(body) if body[:1] in (b"{", b"[") else body


def graph(prompt, seed, w, h, prefix):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "flux1-schnell-fp8.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["1", 1]}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"text": "", "clip": ["1", 1]}},
        "4": {"class_type": "EmptySD3LatentImage", "inputs": {"width": w, "height": h, "batch_size": 1}},
        "5": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "positive": ["2", 0], "negative": ["3", 0],
                                                   "latent_image": ["4", 0], "seed": seed, "steps": 4, "cfg": 1.0,
                                                   "sampler_name": "euler", "scheduler": "simple", "denoise": 1.0}},
        "6": {"class_type": "VAEDecode", "inputs": {"samples": ["5", 0], "vae": ["1", 2]}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["6", 0], "filename_prefix": prefix}},
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--prompts", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--port", type=int, default=8188)
    a = ap.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    for item in json.loads(Path(a.prompts).read_text(encoding="utf8")):
        for seed in item.get("seeds", [1]):
            st = item.get("style", "A")
            text = item["prompt"] + ", " + STYLES.get(st, st) + ("" if item.get("scene") else ", " + ASSET)
            t0 = time.time()
            uid = api(a.port, "prompt", {"prompt": graph(text, seed, item.get("w", 1024), item.get("h", 1024),
                                                         f"dtb/{item['name']}_{seed}")})["prompt_id"]
            while True:
                hist = api(a.port, f"history/{uid}").get(uid)
                if hist:
                    break
                time.sleep(1)
            if hist["status"]["status_str"] != "success":
                print("FAIL", item["name"], seed, str(hist["status"]["messages"])[-600:], flush=True)
                continue
            for img in hist["outputs"]["7"]["images"]:
                q = f"view?filename={img['filename']}&subfolder={img['subfolder']}&type={img['type']}"
                dest = out / f"{item['name']}_{seed}.png"
                dest.write_bytes(api(a.port, q))
                print(f"[ok] {dest} {time.time() - t0:.1f}s", flush=True)


if __name__ == "__main__":
    main()
