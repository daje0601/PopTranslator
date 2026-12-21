# 변경 기록

## v1.0.0 (2026-12-21) · 첫 공개

글자를 선택하고 복사 키를 빠르게 두 번 누르면 마우스 옆에 번역 팝업이 뜨는 무료 로컬 번역기예요. 번역은 내 컴퓨터의 Ollama가 해요.

**받을 파일**

| 파일 | 대상 |
|---|---|
| `PopTranslator-mac-arm64.zip` | Mac (macOS 26 이상, Apple Silicon) |
| `PopTranslator-win-x64.zip` | Windows PC (Intel · AMD) |
| `PopTranslator-win-arm64.zip` | Windows ARM PC (Snapdragon 등), Mac의 Windows 가상머신 |

먼저 [Ollama](https://ollama.com/download)를 설치하고 `ollama pull gemma4:e2b`로 모델을 받아요. 자세한 방법은 저장소 첫 화면(README)의 **1. 설치**에 있어요.

**기능**

- ⌘C C (Mac) / Ctrl+C C (Windows)로 마우스 옆에 번역 팝업. 번역문은 생성되는 대로 바로 보여요
- 언어 자동 감지: 한국어는 영어로, 그 밖의 언어는 한국어로
- 말투 선택: 자동 / 격식 / 반말
- 엔진: gemma4:e2b (기본), translategemma:4b, Ollama의 다른 모델. Mac은 Ollama가 꺼져 있으면 Apple 내장 번역으로 대신해요
- 모델 관리 창: 모델 받기(진행률 · 취소), 삭제, 목록에서 숨기기
- 로그인 시 자동 실행

**알아 둘 점**

- **Windows 버전은 Mac에서 만들고, Mac 위의 가상머신(UTM, Windows 11 ARM64, GPU 없음)에서만 시험했어요.** 실제 Windows PC에서는 아직 시험하지 않았고, x64 exe는 한 번도 실행해 보지 않았어요. 문제가 있으면 Issues에 알려 주세요.
- 코드 서명과 공증이 없어서, 처음 실행할 때 Mac은 "열리지 않음", Windows는 "Windows의 PC 보호" 경고가 떠요. 넘어가는 방법은 README의 설치에 있어요.
- `SHA256SUMS.txt`로 받은 파일이 올라간 파일과 같은지 확인할 수 있어요.
