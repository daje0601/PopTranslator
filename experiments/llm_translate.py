"""Translate samples.tsv with any local OpenAI-compatible server (Ollama, LiteRT-LM, ...).

Usage:
  python3 llm_translate.py <base_url> <model> samples.tsv
  e.g. python3 llm_translate.py http://127.0.0.1:11434/v1 translategemma:4b samples.tsv   # Ollama
       python3 llm_translate.py http://127.0.0.1:9379/v1  gemma4-e2b        samples.tsv   # litert-lm serve

TranslateGemma gets Google's official prompt format; other models get a plain instruction.
"""
import json, sys, time, urllib.request

LANG = {"en": "English", "ko": "Korean", "ja": "Japanese", "zh": "Chinese", "de": "German"}


def build_prompt(model: str, src: str, tgt: str, text: str) -> str:
    S, T = LANG[src], LANG[tgt]
    if "translategemma" in model:
        # Official format: note the two blank lines before the text.
        return (f"You are a professional {S} ({src}) to {T} ({tgt}) translator. Your goal is to accurately "
                f"convey the meaning and nuances of the original {S} text while adhering to {T} grammar, "
                f"vocabulary, and cultural sensitivities.\nProduce only the {T} translation, without any "
                f"additional explanations or commentary. Please translate the following {S} text into {T}:"
                f"\n\n\n{text}")
    return f"Translate the following {S} text into natural {T}. Output only the translation.\n\n{text}"


def translate(base_url: str, model: str, src: str, tgt: str, text: str) -> str:
    body = {"model": model, "temperature": 0, "stream": False,
            "messages": [{"role": "user", "content": build_prompt(model, src, tgt, text)}]}
    req = urllib.request.Request(f"{base_url}/chat/completions", json.dumps(body).encode(),
                                 {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=600) as r:
        return json.load(r)["choices"][0]["message"]["content"].strip()


if __name__ == "__main__":
    base_url, model, path = sys.argv[1].rstrip("/"), sys.argv[2], sys.argv[3]
    translate(base_url, model, "en", "ko", "Hi")  # warm-up: load the model into memory
    for line in open(path, encoding="utf-8"):
        src, tgt, text = line.rstrip("\n").split("\t")
        t0 = time.time()
        out = translate(base_url, model, src, tgt, text)
        print(f"▶ [{src}→{tgt}] [{time.time() - t0:.2f}s] {out}", flush=True)
