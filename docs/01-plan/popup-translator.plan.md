# Plan — PopTranslator (⌘C C 팝업 번역기)

- 작성일: 2026-12-18
- 근거 조사: [../00-research/local-translator-research.md](../00-research/local-translator-research.md)

## 목표

**글자를 드래그하고 ⌘C를 빠르게 두 번 누르면, 마우스 근처에 번역 팝업이 바로 뜨는** Mac 앱. 무료·오프라인.

## 요구사항

| # | 요구사항 | 우선 |
|---|---|---|
| R1 | 다른 앱에서 ⌘C C(⌘ 누른 채 C 두 번, 0.5초 안)를 누르면 복사된 글자로 번역 팝업 표시 | 필수 |
| R2 | 원문 언어 자동 감지. 한국어면 → 영어, 그 외면 → 한국어 | 필수 |
| R3 | 번역 엔진 = **Ollama**(설치된 모델 중 선택) + Apple 내장 번역 | 필수 |
| R4 | Ollama가 꺼져 있으면 Apple 번역으로 자동 대체하고 알려줌 | 필수 |
| R5 | 결과가 글자 단위로 흘러나오듯 표시(스트리밍) | 필수 |
| R6 | 팝업: Esc로 닫기, 다른 곳 클릭 시 닫힘(📌 고정 가능), 언어 바꾸기, 결과 복사, 원문 고쳐서 다시 번역(⌘↩) | 필수 |
| R7 | 메뉴바 아이콘(Dock 아이콘 없음), 엔진 선택 메뉴, 로그인 시 자동 실행 | 필수 |
| R8 | 권한 안내: 손쉬운 사용 권한이 없으면 메뉴에 안내 + 허용 즉시 동작 | 필수 |
| R9 | 말투 선택: 자동(원문 유지) / 격식 / 반말. 팝업·메뉴에서 선택, 기억. Apple 엔진은 비활성 (2026-12-18 추가) | 필수 |
| R10 | 모델 관리 창: Ollama 모델 받기(추천/직접 입력, 진행률·취소), 삭제(확인 창), 엔진 목록에서 숨기기 (2026-12-18 추가) | 필수 |
| R11 | Windows 버전 (C#/WPF): Ctrl+C C, 트레이, 팝업, 말투, 모델 관리. Mac과 같은 프롬프트·Ollama 호출, 공용 코드는 Mac에서 검사. 테스트는 UTM의 Windows 11 ARM (2026-12-18 추가). **완료:** VM에서 기능 점검 27개 통과, 팝업·Esc·바깥 클릭·말투·엔진·트레이·모델 관리 확인 | 필수 |
| R12 | README: Mac·Windows 설치/사용법, 추론 시간, 발열·전력·메모리 측정 (2026-12-18 추가). **완료:** Windows 값은 UTM VM(CPU 전용) 측정 | 필수 |
| R13 | GitHub 공개 준비: MIT 라이선스, .gitignore(빌드 산출물·로컬 경로 파일 제외), Releases용 zip 3개를 만드는 `release.sh`, README 설치를 Releases 기준으로 (2026-12-21 추가). **완료:** Mac 배포본은 ad-hoc 서명(개인 인증서 없음), Windows exe는 VM 시험본과 해시 동일 | 필수 |

## 기술 결정

- **⌘C C 감지**: `NSEvent.addGlobalMonitorForEvents(.keyDown)` — 손쉬운 사용 권한 필요.
  두 번째 ⌘C 후 0.12초 뒤 클립보드(`NSPasteboard`)를 읽는다. 물리 키(keyCode 8) 기준이라 한글 입력 상태에서도 동작.
- **팝업**: `NSPanel`(non-activating) + SwiftUI. 원래 앱의 포커스를 뺏지 않고 떠서, 닫으면 원래 앱으로 자연스럽게 돌아간다.
- **엔진**: 공통 인터페이스 `TranslationEngine` (스트리밍).
  - Apple: `TranslationSession(installedSource:target:)` (macOS 26+).
  - Ollama: 네이티브 `/api/chat` 스트리밍 + `keep_alive: 30m`(모델 상주) + `think: false`. 모델 목록은 `/api/tags`.
  - (사용자 결정 2026-12-18: LiteRT-LM 대신 Ollama 중심으로 간다.)
- **빌드**: Xcode 프로젝트 없이 `swiftc` + 스크립트로 `.app` 조립, Apple Development 인증서로 서명(재빌드해도 권한 유지).
  `swift build`는 쓰지 않음 — SDK 버전이 26.0으로 기록되어 Apple 번역이 언어팩을 못 찾음.
- **기본 엔진**: Gemma 4 E2B(Ollama, `gemma4:e2b`) — 사용자 결정(2026-12-18): 번역이 더 자연스러움, 말투 지시를 정확히 따름.
  TranslateGemma 4B는 선택지로 유지.

## 범위 밖 (이번 버전)

문서(PDF/Word) 번역, 용어집, 번역 기록, LiteRT-LM 엔진.

## 완료 기준

1. `./build.sh` 성공, `.app` 실행 시 메뉴바 아이콘 표시
2. `--selftest`로 Apple·Ollama 엔진 모두 번역 성공, Ollama는 스트리밍 청크 > 1
3. 사용자가 권한 허용 후 실제 앱(Safari 등)에서 ⌘C C → 팝업 확인
