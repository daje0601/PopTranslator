# PopTranslator

**글자를 드래그하고 ⌘C C(⌘ 누른 채 C 두 번)** 를 누르면 마우스 옆에 번역 팝업이 뜨는 메뉴바 앱.
번역은 내 Mac의 **Ollama** 모델로 하고, Ollama가 꺼져 있으면 **Apple 내장 번역**으로 대신한다. 무료·오프라인.

## 설치 / 업데이트

받아서 쓰려면 [상위 README의 설치](../README.md#1-설치)를 보세요(Releases의 zip). 소스에서 빌드하려면:

```bash
./build.sh --install     # 빌드 → ~/Applications/PopTranslator.app 설치 → 실행
./build.sh --release     # 배포용: 개인 인증서 없이 ad-hoc 서명 (보통은 ../release.sh로 실행)
```

처음 실행하면 **손쉬운 사용 권한**을 허용해야 한다 (다른 앱에서 누른 ⌘C를 감지하려면 필요).
시스템 설정 › 개인정보 보호 및 보안 › 손쉬운 사용 › PopTranslator 켜기. 허용하면 재시작 없이 바로 동작한다.

## 사용법

| 동작 | 방법 |
|---|---|
| 번역 | 글자 선택 → ⌘C C |
| 닫기 | Esc, 또는 팝업 바깥 클릭 (📌 고정하면 안 닫힘) |
| 원문 고쳐서 다시 번역 | 원문 칸 수정 → ⌘↩ |
| 번역문 복사 | ⌘⇧C 또는 "번역문 복사" |
| 언어 방향 바꾸기 | ⇆ 버튼 (원문·번역문도 맞바뀜) |
| 엔진 바꾸기 | 팝업 오른쪽 위 메뉴, 또는 메뉴바 아이콘 |
| 말투 (자동/격식/반말) | 팝업 왼쪽 아래, 또는 메뉴바 아이콘. 자동 = 원문 말투 유지. Apple 엔진은 지원 안 함 |
| 모델 받기 / 삭제 / 숨기기 | 메뉴바 아이콘 › 번역 엔진 › 모델 관리… |
| 로그인 시 자동 실행 | 메뉴바 아이콘 › 로그인 시 자동 실행 |

- 언어 자동 감지: 한국어 → 영어, 그 밖의 언어 → 한국어.
- 엔진 목록 = Apple 내장 번역 + Ollama에 설치된 모델 중 숨기지 않은 것. 메뉴를 열 때마다 새로 읽어서, `ollama pull`한 모델도 바로 나온다.
- 모델 관리 창: 체크 해제 = 엔진 목록에서만 숨김(모델은 남음). 🗑 = Ollama에서 완전히 삭제(확인 창 있음, Raycast 등 다른 앱에서도 사라짐).
  추천 모델은 버튼 하나로 받고, 다른 모델은 이름을 직접 입력해 받는다(진행률·취소 지원). 쓰던 모델을 지우면 gemma4:e2b → translategemma:4b → 다른 모델 → Apple 순으로 자동 전환.
- 기본 엔진: `gemma4:e2b` (말투·관용구를 가장 자연스럽게 살리고 격식/반말 지시를 정확히 따름. 없으면 `ollama pull gemma4:e2b`).
  번역 전용 모델 `translategemma:4b`도 선택지로 쓸 수 있다.
- 말투 지시는 TranslateGemma에는 시스템 메시지로, 다른 모델에는 프롬프트 안에 넣는다
  (TranslateGemma는 프롬프트 안의 "반말" 지시를 공손한 부탁 문장에서 무시하는 경우가 있었음).
- 선택한 Ollama 모델은 마지막 사용 후 30분간 메모리에 올려 둔다(빠른 응답용. gemma4:e2b 7.3GB, translategemma:4b 1.8GB + 파일 캐시).
- 속도·발열·메모리 측정 결과와 Windows 버전은 [상위 README](../README.md) 참고.

## 개발

```bash
build/PopTranslator.app/Contents/MacOS/PopTranslator --selftest "번역할 문장" [--tone formal|informal]   # 엔진별 번역을 터미널에 출력
build/PopTranslator.app/Contents/MacOS/PopTranslator --show "문장" --snapshot /tmp/p.png  # 팝업을 그림으로 저장
build/PopTranslator.app/Contents/MacOS/PopTranslator --models --snapshot /tmp/m.png       # 모델 관리 창을 그림으로 저장
build/PopTranslator.app/Contents/MacOS/PopTranslator --print-menu                         # 메뉴바 메뉴 항목 출력
build/PopTranslator.app/Contents/MacOS/PopTranslator --models-test smollm2:135m           # 받기→확인→삭제 시험 (없는 작은 모델로)
```

- `swift build`가 아니라 `./build.sh`로 빌드할 것. SwiftPM은 바이너리에 SDK 버전을 26.0으로 기록하는데,
  그러면 Apple Translation이 설치된 언어팩을 "없음"으로 보고한다 (2026-12, Xcode SDK 27.2에서 확인).
- Apple Development 인증서가 있으면 그걸로 서명한다 → 다시 빌드해도 손쉬운 사용 권한이 유지된다.

| 파일 | 역할 |
|---|---|
| `DoubleCopyMonitor.swift` | 전역 키 감시: ⌘C 두 번(0.5초 안) 감지, Esc |
| `PopupController.swift` | 마우스 옆에 뜨는 플로팅 패널, 닫힘 처리 |
| `TranslatorView.swift` / `TranslatorModel.swift` | 팝업 화면과 상태(번역 실행, 엔진 대체) |
| `Engines.swift` | Apple / Ollama 엔진 (Ollama는 `/api/chat` 스트리밍), 말투(Formality) |
| `ModelManager.swift` / `ModelManagerView.swift` | 모델 관리 창: Ollama `/api/pull`(진행률)·`/api/delete`, 숨기기 |
| `Languages.swift` | 언어 감지(한글 비율 + NaturalLanguage), 언어 이름 |
| `AppDelegate.swift` | 메뉴바 아이콘·메뉴, 권한 처리, 로그인 시 실행 |
