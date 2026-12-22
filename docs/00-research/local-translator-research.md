# 로컬 번역기 만들기 — 조사 노트

- 작성일: 2026-12-18
- 환경: MacBook (Apple M2 Pro, 32GB RAM), macOS 26.6.2, Xcode SDK 27.2, Raycast 1.104.39, Ollama 0.40.19
- 실험 코드: [`experiments/`](../../experiments)

## 1. 결론 요약

**만들 수 있다.** 번역 "엔진"과 "UI 껍데기"를 분리해서 생각하면 된다.

| 구성 요소 | 후보 | 비용 | 오프라인 | 비고 |
|---|---|---|---|---|
| 엔진 A | **macOS 내장 Translation 프레임워크** | 무료 | O | 설치·다운로드 거의 없음. UI 없이 코드로 호출 가능(실측 확인) |
| 엔진 B | **TranslateGemma (Google, 번역 전용 오픈 모델)** + Ollama | 무료 | O | 기술 용어·자연스러움이 A보다 나음. 3.3GB(4B)\~8GB(12B) |
| 엔진 C | **LiteRT-LM + Gemma 4 E2B** (범용 모델) | 무료 | O | 번역 전용 모델은 없지만, 실측에서 관용구·말투를 가장 잘 살림. 2.3GB |
| UI 1 | **Raycast 확장 (직접 제작)** | 무료 | - | 단축키 → 선택 텍스트 번역. 가장 빨리 만들 수 있음 |
| UI 2 | 네이티브 SwiftUI 메뉴바 앱 | 무료 | - | ⌘C 두 번으로 팝업. 손이 더 감 |

추천 조합: **Raycast 확장(UI) + 로컬 LLM 엔진(OpenAI 호환 API) + Apple Translation(가벼운 기본값)**.
로컬 LLM 엔진은 Ollama든 LiteRT-LM이든 같은 API로 부르므로, 모델(TranslateGemma / Gemma 4)은 나중에 바꿔 가며 고를 수 있다.

## 2. 후보별 조사

### 2-1. macOS 내장 번역 (Apple Translation framework)

- 이미 쓸 수 있는 것: 텍스트 선택 → 우클릭 → "번역", 단축어(Shortcuts)의 "텍스트 번역" 동작.
- 개발용 API: `Translation` 프레임워크 (macOS 15+). **macOS 26부터 `TranslationSession(installedSource:target:)`로 UI 없이 직접 세션을 만들 수 있다** — 로컬 SDK의 `Translation.swiftinterface`에서 `@available(macOS 26.0)` 확인.
  - 언어팩이 설치돼 있어야 함 (`LanguageAvailability().status(from:to:)` == `.installed`). 설정 → 일반 → 언어 및 지역 → 번역 언어.
  - macOS 26.4+에서는 `preferredStrategy` 옵션 추가.
- 실측: 문장당 약 1\~2초 (매번 프로세스를 새로 띄운 시간 포함. 상주 앱이면 더 빠를 것).
- 품질: 일상 문장은 자연스러움. 관용구("boil the ocean" → "바다를 끓이고")와 기술 용어("embeddings" → "인포메이션")에서 약함.

### 2-2. Raycast

- 내장 **Translator 명령은 Pro(유료) 기능**.
- Raycast AI + 로컬 모델(Ollama): v1.99(2025-05)에 무료 사용자에게도 열렸으나, **Raycast v2부터는 Pro 전용**으로 바뀜. 현재 설치본은 v1.104라 지금은 될 수도 있지만, v2로 넘어가면 막힐 가능성이 높아 기대기 어렵다.
- **확장(Extension)과 Script Command는 무료로 직접 만들 수 있다** (TypeScript + React, Node 필요 — 설치돼 있음 v25.2.1). 확장에서 Ollama HTTP API나 Swift로 만든 번역 바이너리를 호출하면 Pro 없이 "선택 → 번역" 흐름을 만들 수 있다.
- 무료로 당장 쓸 수 있는 스토어 확장: "Google Translate"(온라인, 텍스트가 Google로 전송됨), "Deepcast"(외부 번역 서비스 API 키 필요 — 무료 등급 조건은 미확인).

### 2-3. LiteRT-LM (Google)

- Google의 온디바이스 LLM 실행 엔진(Apache-2.0). Android/iOS/**macOS**/Windows/Linux/Web 지원. macOS는 CPU + GPU(Metal).
- 사용법: `uvx --from litert-lm litert-lm ...` (Python CLI), Python API(`litert-lm-api`), Swift(초기 프리뷰, SwiftPM).
- `litert-lm serve` → **OpenAI 호환 HTTP 서버** (기본 포트 9379, v0.21.0 기준 기본 host는 127.0.0.1 — 문서에는 0.0.0.0으로 적혀 있으니 `--host 127.0.0.1`을 명시하는 게 안전).
- 모델: Hugging Face `litert-community`의 `.litertlm` 파일. Gemma 4 (E2B/E4B/12B/26B/31B), Qwen 3/3.5 등.
- **한계: TranslateGemma의 `.litertlm` 버전이 없음** (litert-community 200개 모델 확인, 번역 전용 없음). 범용 Gemma 4로 번역해야 함.
- **주의: `serve`는 기본이 CPU**. GPU로 돌리려면 설정 파일에 `"backend": "gpu"`를 주고 `--config`로 넘긴다 (`experiments/litert-config.json`). Mac에서 GPU 백엔드는 WebGPU(내부적으로 Metal)로 동작.
- 벤치마크 (Gemma 4 E2B, 128 토큰 입력/출력, M2 Pro):

  | 백엔드 | 입력 처리 | 출력 생성 | 첫 토큰까지 | 초기화 |
  |---|---|---|---|---|
  | CPU | 432 tok/s | 31 tok/s | 0.33초 | 0.3초 |
  | GPU | 2,232 tok/s | 73 tok/s | 0.07초 | 3.4초 |

### 2-4. (조사 중 발견) TranslateGemma

- Google이 2026-01-15 공개한 **번역 전용 오픈 모델** (Gemma 3 기반, 4B/12B/27B, 55개 언어, 한국어 포함).
- Google 발표: 12B가 Gemma 3 27B 기본 모델보다 번역 벤치마크(WMT24++)에서 우수. 4B는 모바일, 12B는 노트북용 권장.
- **Ollama 공식 라이브러리에 있음**: `ollama pull translategemma:4b` / `:12b` / `:27b`. MLX·GGUF 변환본도 Hugging Face에 있음.
- 정해진 프롬프트 형식이 있음 (`experiments/llm_translate.py`의 `build_prompt` 참고 — 본문 앞 빈 줄 2개 주의).
- 실측: 4B, 문장당 약 0.5\~1초 (모델 로드 후).

## 3. 아키텍처 스케치

```
[UI]  Raycast 확장  ──or──  SwiftUI 메뉴바 앱 (⌘C×2)
         │
         ▼   translate(text, src, tgt) 공통 인터페이스
[엔진] ┌ Apple Translation (Swift 헬퍼 바이너리 / 앱 내장)  — 빠름, 무설치
       └ OpenAI 호환 HTTP (Ollama: TranslateGemma / LiteRT-LM: Gemma 4) — 품질
```

- Ollama와 LiteRT-LM 모두 OpenAI 호환 `/v1/chat/completions`를 제공 → 클라이언트 코드 하나로 엔진 교체 가능 (`experiments/llm_translate.py`가 그 예).
- 언어 자동 감지: Apple `NaturalLanguage`의 `NLLanguageRecognizer`, 또는 `LanguageAvailability.status(for:to:)`.
- "격식/비격식 톤" 같은 기능은 TranslateGemma(고정 프롬프트)보다 범용 LLM 쪽이 프롬프트로 조절하기 쉬움.

## 4. 실측 결과 (M2 Pro 32GB)

테스트 문장: `experiments/samples.tsv`

| 문장 | Apple Translation | TranslateGemma 4B (Ollama) |
|---|---|---|
| We should circle back on this after the stand-up; I don't want to boil the ocean before we have buy-in from legal. | 우리는 스탠드업 후에 이것에 대해 다시 돌아봐야 합니다. 저는 법률팀의 승인을 받기 전에 **바다를 끓이고** 싶지 않습니다. | 우리는 스탠드업 후 이 문제에 다시 논의해야 합니다. **법부**의 승인을 먼저 얻은 후에, 불필요한 논쟁을 피하고 싶습니다. |
| To reduce latency, the service caches embeddings in Redis and falls back to recomputing them when the cache misses. | 지연을 줄이기 위해, 서비스는 캐시를 통해 Redis에 **인포메이션**을 저장하고, 캐시가 실패할 경우 다시 계산하도록 하도록 합니다. | 지연 시간을 줄이기 위해, 서비스는 **임베딩**을 Redis에 캐시하고, 캐시가 없을 경우 다시 계산합니다. |
| It's raining cats and dogs, so let's just order in tonight. | 비가 엄청 오니까 오늘 저녁은 그냥 배달 시켜 먹자. | 비가 엄청 많이 오니, 오늘 저녁은 배달 음식을 시키는 것이 좋겠습니다. |
| 이번 분기에는 신규 기능 출시보다 기존 사용자의 이탈을 줄이는 데 집중하기로 했습니다. | This quarter, we decided to focus on reducing the **departure** of existing users rather than releasing new features. | This quarter, we have decided to prioritize reducing customer **churn** rather than launching new features. |
| 회의 끝나고 잠깐 얘기 좀 할 수 있을까요? 급한 건 아니에요. | Can we talk for a while after the meeting? It's not urgent. | Could I have a few minutes to chat after the meeting? It's not urgent. |
| 이 함수는 입력값이 비어 있으면 예외를 던지지 않고 빈 배열을 반환합니다. | This function returns an empty array without throwing an exception if the input value is empty. | This function does not throw an exception if the input value is empty; instead, it returns an empty array. |
| 문장당 시간 | 1.1\~2.3초 (프로세스 시작 포함) | 0.5\~1.0초 (모델 로드 후) |

**LiteRT-LM + Gemma 4 E2B (GPU)** — 같은 문장:

| 문장 | 결과 |
|---|---|
| circle back / boil the ocean | 스탠드업 후에 다시 이야기합시다. 법무팀의 동의를 얻기 전에 너무 많은 것을 고민하고 싶지 않아요. |
| caches embeddings in Redis | 지연 시간을 줄이기 위해, 서비스는 임베딩을 Redis에 캐시하고 캐시가 없을 경우 다시 계산합니다. |
| raining cats and dogs | 비가 엄청나게 오니까 오늘 저녁은 그냥 배달시켜 먹자. |
| 이탈을 줄이는 데 집중 | This quarter, we've decided to focus on reducing user churn rather than launching new features. |
| 잠깐 얘기 좀 | Could we talk for a moment after the meeting? It's not urgent. |
| 빈 배열을 반환 | This function returns an empty array instead of throwing an exception if the input value is empty. |
| 문장당 시간 | 0.9\~1.2초 (GPU) / 1.6\~2.3초 (CPU) |

**관찰** (6문장뿐이라 참고용):
- Apple: 가장 손쉽지만 관용구를 직역하고 전문 용어를 틀림.
- TranslateGemma 4B: 가장 빠르고 용어가 정확하지만, 오타("법부")가 나오고 반말을 존댓말로 바꿈.
- Gemma 4 E2B: 관용구 뜻을 살리고 원문 말투(반말/존댓말)를 유지. 이번 표본에서는 가장 자연스러웠음.
- 결정은 100문장 정도의 내 실제 사용 문장으로 다시 비교한 뒤에 하는 게 맞다.

## 5. 다음 단계 후보

1. 실제로 자주 번역하는 문장으로 `samples.tsv`를 늘려 엔진 재비교 (TranslateGemma 12B, Gemma 4 E4B 포함 — 32GB RAM이면 충분).
2. Raycast 확장 프로토타입: "선택 텍스트 번역" 명령 1개 + 엔진 선택(Apple / 로컬 LLM URL·모델) 설정.
3. (선택) ⌘C 두 번 → 팝업이 꼭 필요하면 SwiftUI 메뉴바 앱으로.

## 6. 재현 방법

```bash
cd experiments
# Apple
swiftc -O apple_translate.swift -o apple_translate && ./apple_translate en ko "Hello"
# Ollama + TranslateGemma
ollama pull translategemma:4b
python3 llm_translate.py http://127.0.0.1:11434/v1 translategemma:4b samples.tsv
# LiteRT-LM + Gemma 4 E2B (GPU)
uvx --from litert-lm litert-lm import --from-huggingface-repo=litert-community/gemma-4-E2B-it-litert-lm gemma-4-E2B-it.litertlm gemma4-e2b
uvx --from litert-lm litert-lm serve --config litert-config.json --host 127.0.0.1   # 다른 터미널
python3 llm_translate.py http://127.0.0.1:9379/v1 gemma4-e2b samples.tsv
```

정리할 때: `ollama rm translategemma:4b` (3.3GB), `uvx --from litert-lm litert-lm delete gemma4-e2b` (2.3GB).

## 출처

- LiteRT-LM: https://developers.google.com/edge/litert-lm , https://github.com/google-ai-edge/LiteRT-LM
- Apple Translation: https://developer.apple.com/documentation/translation/translationsession , https://developer.apple.com/documentation/translation/translating-text-within-your-app
- TranslateGemma: https://blog.google/innovation-and-ai/technology/developers-tools/translategemma/ , https://arxiv.org/abs/2601.09012 , https://ollama.com/library/translategemma
- Raycast: https://manual.raycast.com/translate , https://www.raycast.com/guides/how-to-translate-text-on-mac , https://manual.raycast.com/ai/local-models , https://manual.raycast.com/ai/byoai , https://www.raycast.com/gebeto/translate
