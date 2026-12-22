# PopTranslator

**복사 키 두 번으로 여는 무료 로컬 번역 팝업 (Mac · Windows)**

글자를 선택하고 복사 키를 빠르게 두 번(Mac **⌘C C**, Windows **Ctrl+C C**) 누르면 마우스 옆에 번역 팝업이 떠요.
번역은 내 컴퓨터의 [Ollama](https://ollama.com) 모델이 해요. 그래서 **무료**이고, **인터넷 없이도** 되고, 번역할 문장이 **밖으로 나가지 않아요**.

**[⬇ 최신 버전 받기](../../releases/latest)** · Mac (Apple Silicon) · Windows (x64 · ARM64) · [MIT 라이선스](LICENSE)

> [!IMPORTANT]
> **Windows 버전은 Mac에서 만들고, Mac 위의 가상머신에서만 시험했어요.**
> Windows 앱은 Mac(Apple Silicon)에서 빌드하고, Mac에서 돌린 [UTM](https://mac.getutm.app) 가상머신(Windows 11 ARM64, GPU 없음)에서 기능을 확인했어요.
> 실제 Windows PC, 특히 Intel · AMD(x64) PC에서는 아직 시험하지 않았어요. 아래의 Windows 속도 · 발열 · 메모리 수치도 모두 이 가상머신에서 잰 값이에요.
> 실제 PC에서 써 보고 문제가 있으면 [Issues](../../issues)에 알려 주세요.

| Mac | Windows |
|---|---|
| <img src="docs/images/mac-popup.png" width="400" alt="Mac 번역 팝업: 영어 문장을 한국어로 0.5초 만에 번역"> | <img src="docs/images/windows-popup.png" width="400" alt="Windows 번역 팝업: 메모장에서 선택한 영어 문장을 격식체 한국어로 번역"> |
| ⌘C C → 0.5초 만에 번역 (gemma4:e2b, 말투 자동) | 메모장에서 Ctrl+C C → 격식체로 번역 (GPU 없는 가상머신이라 3.8초) |

## 주요 기능

- **어느 앱에서나 복사 키 두 번으로 번역해요.** 번역문은 만들어지는 대로 바로 보여요.
- **언어를 자동으로 감지해요.** 한국어는 영어로, 그 밖의 언어는 한국어로 번역해요.
- **말투를 고를 수 있어요.** 자동(원문 말투 유지) / 격식 / 반말.
- **모델을 고르고 관리해요.** gemma4:e2b(기본), translategemma:4b, Ollama의 다른 모델 중에서 골라 쓰고, 앱 안에서 받거나 지워요.
- **빨라요.** 한 문장에 Mac(M2 Pro)은 0.4초, GPU 없는 Windows 가상머신은 2.4초 걸렸어요(중앙값).
- **Mac은 Ollama가 꺼져 있어도** Apple 내장 번역으로 대신해요.

| | Mac | Windows |
|---|---|---|
| 단축키 | ⌘C C | Ctrl+C C |
| 앱 위치 | 메뉴바 아이콘 | 작업 표시줄 오른쪽 알림 영역(트레이) 아이콘 |
| 번역 엔진 | Ollama 모델 + **Apple 내장 번역**(Ollama가 꺼져 있으면 자동으로 대신 사용) | Ollama 모델 |
| 필요한 권한 | 손쉬운 사용 (다른 앱의 ⌘C 감지) | 없음 |
| 요구 사항 | macOS 26 이상, Apple Silicon | Windows 10 22H2 이상 / 11, x64 또는 ARM64 |
| 앱 크기 · 메모리 | 0.8 MB · 35 MB | 150\~163 MB(.NET 포함 단일 파일, zip 57\~62 MB) · 19 MB (번역 후 62 MB) |
| 소스 | [`PopTranslator/`](PopTranslator/) (Swift) | [`PopTranslator.Windows/`](PopTranslator.Windows/) (C# / WPF) |

**목차:** [설치](#1-설치) · [사용 방법](#2-사용-방법) · [번역 속도](#3-번역-속도-추론-시간) · [발열과 리소스](#4-발열-전력-리소스) · [모델 고르기](#5-어떤-모델을-쓸까) · [문제 해결](#6-문제-해결) · [개발](#7-개발) · [만든 계기](#만든-계기) · [알려진 한계](#알려진-한계) · [라이선스](#라이선스)

## 1. 설치

순서는 이래요: ① Ollama와 번역 모델 설치 → ② 앱 받기 → ③ 처음 한 번 실행 허용.

### ① Ollama와 번역 모델 (Mac · Windows 공통)

1. [ollama.com/download](https://ollama.com/download)에서 Ollama를 설치하고 실행해요.
2. 번역 모델을 받아요. 터미널에서 받거나, 앱을 설치한 뒤 **모델 관리** 창에서 버튼으로 받아도 돼요.
   ```bash
   ollama pull gemma4:e2b          # 기본 엔진: 가장 자연스러워요 (Mac 7.5 GB, Windows 4.6 GB)
   ollama pull translategemma:4b   # 선택: 번역 전용, 메모리를 덜 써요 (3.3 GB)
   ```

### ② Mac (macOS 26 이상, Apple Silicon)

1. **[PopTranslator-mac-arm64.zip](../../releases/latest/download/PopTranslator-mac-arm64.zip)** 을 받아요. 더블클릭해서 풀고, `PopTranslator.app`을 **응용 프로그램** 폴더로 옮겨요.
2. 앱을 열면 처음 한 번 **"열리지 않음"** 경고가 떠요. Apple 공증을 받지 않은 무료 앱이라서 그래요.
   1. 경고 창에서 **완료**를 눌러요.
   2. **시스템 설정 › 개인정보 보호 및 보안**에서 아래쪽 보안 항목의 **그래도 열기**를 누르고 암호를 입력해요.
   3. 터미널이 편하면 이 한 줄로 대신할 수 있어요: `xattr -dr com.apple.quarantine /Applications/PopTranslator.app`
3. **손쉬운 사용 권한**을 허용해요: 시스템 설정 › 개인정보 보호 및 보안 › 손쉬운 사용 › PopTranslator 켜기.
   다른 앱에서 누른 ⌘C를 감지하려면 필요해요. 허용하면 재시작 없이 바로 동작해요.
4. 메뉴바에 아이콘이 생기면 끝이에요. 메뉴바 아이콘 › **로그인 시 자동 실행**을 켜 두면 편해요.

- **새 버전으로 바꾼 뒤** ⌘C C가 안 되면: 손쉬운 사용 목록에서 PopTranslator를 − 버튼으로 지우고 다시 켜요. 앱이 바뀌면 macOS가 예전 허용을 인정하지 않아요.
- 지우기: 메뉴바 아이콘 › 로그인 시 자동 실행 끄기 → 종료 → `PopTranslator.app` 삭제.

### ③ Windows (Windows 10 22H2 이상 또는 11)

> Mac 위의 Windows 11 ARM64 가상머신에서만 시험했어요. 실제 PC에서는 아직 시험 전이에요([위 안내](#poptranslator) 참고).

1. 내 PC에 맞는 파일을 받아요. **설정 › 시스템 › 정보 › 시스템 종류**에서 확인할 수 있어요.
   - "x64 기반 프로세서" (대부분의 Intel · AMD PC): **[PopTranslator-win-x64.zip](../../releases/latest/download/PopTranslator-win-x64.zip)**
   - "ARM 기반 프로세서" (Snapdragon 등, Mac의 Windows 가상머신): **[PopTranslator-win-arm64.zip](../../releases/latest/download/PopTranslator-win-arm64.zip)**
2. 원하는 폴더에 풀어요(예: `%LOCALAPPDATA%\Programs\PopTranslator\`). `PopTranslator.exe` 파일 하나가 나와요. 설치 과정은 없고, .NET을 따로 설치할 필요도 없어요.
3. 실행하면 처음 한 번 **"Windows의 PC 보호"** 창이 떠요(코드 서명이 없는 앱이라서). **추가 정보 → 실행**을 누르세요.
4. 알림 영역에 아이콘이 생겨요. Windows 11에서는 **^** 안에 숨어 있을 수 있으니 작업 표시줄로 끌어다 놓으면 편해요.
5. 트레이 메뉴 › **Windows 시작 시 자동 실행**을 켜면 로그인할 때 자동으로 실행돼요. 실행 파일 위치가 기록되니, 폴더를 정한 다음에 켜세요.

- Ollama도 ARM64용이 있어요. Windows 11 ARM 가상머신에서 실행해 확인했어요.
- 설정 파일: `%APPDATA%\PopTranslator\settings.json`. 예를 들어 `OllamaUrl`을 바꾸면 다른 PC의 Ollama를 쓸 수 있어요. 다만 이때는 번역할 문장이 암호화되지 않은 채 네트워크를 거쳐 그 PC로 가니, 믿을 수 있는 네트워크에서만 쓰세요.
- 지우기: 트레이 › 자동 실행 끄기 → 종료 → exe와 `%APPDATA%\PopTranslator` 폴더 삭제.

### 받은 파일 확인 (선택)

[Releases](../../releases/latest)의 `SHA256SUMS.txt`와 값이 같으면, 받은 파일이 올라간 파일과 똑같은 거예요.
- Mac 터미널: `shasum -a 256 PopTranslator-mac-arm64.zip`
- Windows PowerShell: `Get-FileHash PopTranslator-win-x64.zip`

소스에서 직접 빌드하려면 [7. 개발](#7-개발)을 보세요.

## 2. 사용 방법

| 동작 | Mac | Windows |
|---|---|---|
| 번역 | 글자 선택 → **⌘C를 0.5초 안에 두 번** | 글자 선택 → **Ctrl+C를 0.5초 안에 두 번** |
| 닫기 | Esc, 또는 팝업 바깥 클릭 | Esc, 또는 팝업 바깥 클릭 |
| 열어 두기 | 📌 고정 | 📌 고정 |
| 원문 고쳐서 다시 번역 | 원문 칸 수정 → ⌘↩ | 원문 칸 수정 → Ctrl+Enter |
| 번역문 복사 | ⌘⇧C | Ctrl+Shift+C |
| 언어 방향 바꾸기 | ⇆ 버튼 | ⇆ 버튼 |
| 엔진(모델) 바꾸기 | 팝업 오른쪽 위, 또는 메뉴바 아이콘 | 팝업 오른쪽 위, 또는 트레이 아이콘 |
| 말투: 자동 / 격식 / 반말 | 팝업 왼쪽 아래, 또는 메뉴바 아이콘 | 팝업 왼쪽 아래, 또는 트레이 아이콘 |
| 모델 받기 · 삭제 · 숨기기 | 메뉴바 › 번역 엔진 › 모델 관리… | 트레이 › 모델 관리… |
| 로그인 시 자동 실행 | 메뉴바 › 로그인 시 자동 실행 | 트레이 › Windows 시작 시 자동 실행 |

- **언어:** 한국어는 영어로, 그 밖의 언어는 한국어로 번역해요. 언어는 자동으로 감지해요.
  - Mac은 Apple의 언어 인식을 써요.
  - Windows는 글자 체계와 자주 쓰는 단어로 판단해요. 14개 언어를 시험해서 모두 맞았어요.
  - 감지가 틀리면 팝업에서 언어를 바꾸면 바로 다시 번역해요.
- **말투:** "자동"은 원문 말투를 그대로 따라가요. "격식"은 존댓말, "반말"은 친구에게 하듯 번역해요. 같은 문장을 각각 이렇게 옮겨요.
  - 격식: *"내일까지 파일을 보내주실 수 있나요?"*
  - 반말: *"내일까지 파일 좀 보내줄 수 있어?"*
- **모델 관리 창:**
  - 체크 해제: 엔진 목록에서만 숨겨요. 모델은 그대로 남아요.
  - 휴지통: Ollama에서 완전히 지워요. 확인 창이 뜨고, Raycast처럼 같은 Ollama를 쓰는 다른 앱에서도 사라져요.
  - 쓰던 모델을 지우면 gemma4:e2b → translategemma:4b → 다른 모델 순서로 자동으로 바꿔요.
- **Ollama가 꺼져 있을 때:**
  - Mac: Apple 내장 번역으로 대신해요.
  - Windows: 팝업에 **"Ollama 받기"** 버튼이 떠요.
- **쓰던 모델이 없을 때:**
  - Mac: 설치된 다른 모델로 자동으로 바꾸고, 모델이 하나도 없으면 Apple 내장 번역을 써요. 모델은 메뉴바 › 번역 엔진 › 모델 관리…에서 받아요.
  - Windows: 팝업에 **"모델 관리 열기"** 버튼이 떠요.

## 3. 번역 속도 (추론 시간)

같은 6문장(영→한 3개, 한→영 3개: 관용구, 기술 문장, 회의 문장)을 앱과 **똑같은 프롬프트와 Ollama 호출**로 번역해서 쟀어요.
측정 코드는 [`PopTranslator.Windows/CoreCheck/Bench.cs`](PopTranslator.Windows/CoreCheck/Bench.cs)이고, 원본 결과는 [`experiments/bench/results/`](experiments/bench/results/)에 있어요.

### Mac: MacBook Pro 16" (M2 Pro 12코어, 32 GB), macOS 26.6.2, Ollama 0.40.19, 전원 연결

| | **gemma4:e2b** (기본) | translategemma:4b |
|---|---|---|
| 평소 1문장 번역 (중앙값 · 최대, 18회) | **0.38초** · 0.56초 | 0.61초 · 0.92초 |
| ┗ 영→한 / 한→영 중앙값 | 0.43초 / 0.31초 | 0.72초 / 0.59초 |
| 첫 글자가 뜨기까지 | **0.08초** | 0.19초 |
| 생성 속도 | 63 토큰/초 | 52 토큰/초 |
| 첫 번역 (모델을 메모리에 올리는 시간 포함) | 5.9초 (올리기 5.3초) | 4.0초 (올리기 2.9초) |
| 60초 동안 쉬지 않고 번역 | 196문장 | 103문장 |
| 실행 방식 | MLX, GPU | llama.cpp, GPU |

- 앱은 Mac을 켤 때와 엔진을 바꿀 때 모델을 미리 메모리에 올려 둬요. 그래서 "첫 번역"이 느린 건 Mac을 켜고 처음 한 번, 또는 30분 넘게 안 썼을 때뿐이에요.
- 글자는 생성되는 대로 바로 보여줘요. 체감 속도는 "첫 글자" 시간에 가까워요.

### Windows: UTM 가상머신 (같은 Mac 위 Windows 11 ARM64, CPU 6개 · RAM 12 GB), Ollama 0.40.24, GPU 없음

| | **gemma4:e2b** (기본) | translategemma:4b |
|---|---|---|
| 평소 1문장 번역 (중앙값 · 최대, 18회) | **2.4초** · 3.6초 | 5.7초 · 6.5초 |
| ┗ 영→한 / 한→영 중앙값 | 3.1초 / 2.4초 | 2.8초 / 5.7초 |
| 첫 글자가 뜨기까지 | **1.0초** | 4.4초 |
| 생성 속도 | 13 토큰/초 | 16 토큰/초 |
| 첫 번역 (모델을 메모리에 올리는 시간 포함) | 22.1초 (올리기 14.4초) | 15.2초 (올리기 7.4초) |
| 60초 동안 쉬지 않고 번역 | 25문장 | 17문장 |
| 실행 방식 | llama.cpp, CPU | llama.cpp, CPU |

- **가상머신은 Mac의 GPU를 쓰지 못해서 CPU로만 번역해요.** 같은 Mac에서 직접 돌릴 때보다 gemma4:e2b는 약 6배, translategemma:4b는 약 9배 느려요.
- **실제 Windows PC에서는 이렇게 달라져요.**
  - GPU가 없는 PC는 CPU 성능에 따라 이 표와 비슷하거나 더 느려요.
  - Ollama가 지원하는 GPU(NVIDIA 등)가 있으면 Ollama가 GPU를 자동으로 써서 훨씬 빨라져요. 직접 측정하지는 않았어요.
- **GPU가 없다면 gemma4:e2b가 확실히 나아요.** translategemma는 모델이 크고 번역 지시문도 길어요. 그래서 CPU로는 지시문을 읽는 데만 4초 넘게 걸려요(첫 글자 4.4초).
- Ollama는 CPU 6개 중 절반쯤(3개 분량)을 썼어요.

## 4. 발열, 전력, 리소스

### Mac: 발열과 전력

[macmon](https://github.com/vladkens/macmon)(sudo 없이 동작)으로 1초마다 쟀어요. 기준값(대기)에는 측정 중에 켜져 있던 다른 앱(브라우저, 보안 프로그램 등)의 사용량도 포함돼요.
측정 당시에는 백그라운드 보안 프로그램이 CPU를 계속 쓰고 있었어요. 그 프로그램을 지운 뒤 같은 Mac의 대기 칩 전력은 2\~4 W였어요(아래 Windows 발열 표의 대기값).

| 상태 | 칩 전력 (CPU + GPU) | 노트북 전체 전력 | GPU 온도 | 팬 |
|---|---|---|---|---|
| 대기 (번역 안 함) | 14 W (11 + 0.5) | 31\~33 W | 56\~65°C | 2,250\~2,550 rpm |
| gemma4:e2b, **60초 연속** 번역 | 39 W (12 + 17.6) | 66 W | 69 → 77°C (최고 78°C) | 변화 없음 (\~2,300 rpm) |
| translategemma:4b, **60초 연속** 번역 | 46 W (12 + 24.2) | 78 W | 79 → 88°C (최고 88°C) | 변화 없음 (\~2,300 rpm) |

- **평소처럼 쓰면 거의 느끼지 못해요.** 번역 한 번에 GPU가 0.4\~0.6초만 일하고 바로 쉬어요.
  - 60초 내내 번역(약 200문장)해도 팬 속도는 그대로였고, GPU 온도가 8\~9°C 올랐어요.
- **번역 1회에 드는 에너지:** 대기 대비 늘어난 칩 전력으로 계산했어요.
  - gemma4:e2b: 약 7 J. 배터리 1%(1 Wh)로 약 500번 번역할 수 있어요.
  - translategemma:4b: 약 19 J. 같은 배터리로 약 190번이에요.
- **translategemma가 모델은 더 작은데 더 뜨겁고 전력도 더 써요.** gemma4:e2b는 Apple 칩에 맞춘 MLX로 돌아서, 더 빠르고 효율적이에요.

### Mac: 메모리

| 항목 | 메모리 |
|---|---|
| PopTranslator 앱 | **35 MB**, 대기 중 CPU 0% (1시간 동안 CPU를 쓴 시간 4초) |
| gemma4:e2b (모델이 올라가 있을 때) | **7.3 GB** (GPU 공용 메모리) |
| translategemma:4b | 1.8 GB. 모델 파일(약 3 GB)은 macOS 파일 캐시로 연결돼, 메모리가 모자라면 회수돼요 |

- 모델은 **마지막 번역 후 30분 동안** 메모리에 남아 있다가 자동으로 내려가요. 다음 번역을 빠르게 하려는 설정이에요.
- **메모리가 16 GB 이하이거나 빠듯하면** translategemma:4b를 쓰세요. 측정한 Mac도 다른 앱 때문에 스왑을 15 GB 쓰고 있었어요.
  - Ollama 메뉴에서 Quit을 누르면 모델 메모리를 바로 비울 수 있어요.

### Windows: 메모리와 CPU (위와 같은 가상머신)

벤치마크 프로그램이 Windows API로 1초마다 기록했어요([`WinSampler.cs`](PopTranslator.Windows/CoreCheck/WinSampler.cs)).

| 항목 | 값 |
|---|---|
| PopTranslator 앱, 새로 실행해 대기 | 전용 메모리 **19 MB** (작업 집합 82 MB) |
| 팝업으로 번역한 뒤 대기 | 전용 메모리 62 MB (작업 집합 151 MB) |
| 앱 대기 중 CPU | 60초 동안 0\~47 ms, 사실상 0% |
| 번역 중 Ollama 메모리 | gemma4:e2b **5.0 GB**, translategemma:4b 3.8 GB |
| 번역 중 Windows 전체 CPU | gemma4:e2b 51\~55%, translategemma:4b 70\~75% (대기 3\~14%) |

- 작업 관리자의 "메모리" 열에 나오는 값이 전용 메모리예요.
- **exe를 압축하지 않은 이유:** 압축한 단일 파일은 시작할 때 안의 라이브러리를 메모리에 풀어 놓아요. 그래서 압축본은 대기 중 전용 메모리가 111 MB, 번역 후 148 MB였어요.
  - 파일 크기(63 → 163 MB)를 내주고 메모리를 줄였어요.
  - 배포할 때는 zip으로 묶어서 57\~62 MB예요.

### Windows: 발열 (가상머신의 열은 Mac이 내요)

가상머신으로 번역하는 동안 Mac을 macmon으로 쟀어요.

| 상태 | 칩 전력 (그중 CPU) | 노트북 전체 전력 | CPU 온도 평균 (최고) | 팬 |
|---|---|---|---|---|
| 대기 (가상머신 켜 둠) | 2\~4 W | 7\~10 W | 52\~56°C | 약 1,400 rpm |
| gemma4:e2b, **60초 연속** 번역 | 21 W (19 W) | 28 W | 72°C (74°C) | 변화 없음 |
| translategemma:4b, **60초 연속** 번역 | 27 W (24 W) | 38 W | 84°C (86°C) | 변화 없음 |

- **번역 1회에 드는 에너지:** gemma4:e2b 약 40 J, translategemma:4b 약 95 J이에요. Mac에서 직접 돌릴 때(7 J, 19 J)의 5\~6배예요. GPU 대신 CPU로 계산하기 때문이에요.
- **실제 Windows PC의 온도:** 작업 관리자 › 성능 탭에서 GPU 온도를 볼 수 있어요. CPU 온도는 Windows가 기본으로 보여 주지 않아서 제조사 도구나 HWiNFO 같은 프로그램이 필요해요.

## 5. 어떤 모델을 쓸까

| 모델 | 장점 | 단점 |
|---|---|---|
| **gemma4:e2b** (기본) | 가장 자연스러워요. 말투(격식/반말)를 정확히 따르고, Mac에서 가장 빠르고 시원해요 | 메모리 7.3 GB |
| translategemma:4b | 번역 전용이라 메모리를 덜 써요 (Mac 1.8 GB + 파일 캐시, Windows 3.8 GB) | 공손하게 옮기는 경향이 있고 가끔 오타가 있어요(예: "법무" → "법부"). Mac에서는 더 뜨겁고, GPU 없는 PC에서는 첫 글자까지 4초 넘게 걸려요 |

같은 문장을 두 모델이 번역한 결과예요(측정 때 그대로).

| 원문 | gemma4:e2b | translategemma:4b |
|---|---|---|
| It's raining cats and dogs, so let's just order in tonight. | 비가 장대하게 오니 오늘 저녁에 그냥 배달시켜 먹자. | 비가 엄청 많이 오니, 오늘 저녁은 배달 음식을 시키는 것이 좋겠습니다. |
| 회의 끝나고 잠깐 얘기 좀 할 수 있을까요? 급한 건 아니에요. | Can we talk for a bit after the meeting? It's nothing urgent. | Could I have a few minutes to chat after the meeting? It's not urgent. |

둘 다 "boil the ocean"(일을 너무 크게 벌이다) 같은 업계 관용구는 글자 그대로 옮기기도 해요. 중요한 문서라면 번역문을 한 번 확인하세요.

## 6. 문제 해결

| 증상 | 해결 |
|---|---|
| ⌘C C를 눌러도 팝업이 안 떠요 (Mac) | 메뉴바에 아이콘이 있는지, 시스템 설정 › 개인정보 보호 및 보안 › 손쉬운 사용에서 PopTranslator가 켜져 있는지 확인해요. 새 버전으로 바꿨다면 목록에서 − 버튼으로 지우고 다시 켜요 |
| Ctrl+C C를 눌러도 팝업이 안 떠요 (Windows) | 알림 영역(**^** 안 포함)에 아이콘이 있는지 확인해요. 관리자 권한으로 실행 중인 앱에서 누른 키는 감지하지 못해요 |
| 가끔만 떠요 | 두 번째 C를 0.5초 안에 눌러야 해요 |
| Ollama에 연결할 수 없다고 나와요 | Ollama 앱이 켜져 있는지 확인해요. Mac은 그동안 Apple 내장 번역으로 대신해요. Windows는 팝업의 **Ollama 받기** 버튼으로 설치 페이지를 열 수 있어요 |
| 모델이 없다고 나와요 (Windows) / Apple 내장 번역만 써요 (Mac) | Windows는 팝업의 **모델 관리 열기**, Mac은 메뉴바 › 번역 엔진 › **모델 관리…**에서 gemma4:e2b를 받아요. 터미널에서 `ollama pull gemma4:e2b`로 받아도 돼요 |
| 첫 번역만 느려요 | 모델을 메모리에 올리는 시간이에요. 첫 번역은 Mac 4\~6초, GPU 없는 가상머신 15\~22초 걸렸어요. 그다음부터는 빨라요. 30분 동안 안 쓰면 모델이 내려가서 다시 한 번 느려져요 |
| 메모리가 부족해요 | translategemma:4b로 바꾸거나, 다 쓴 뒤 Ollama를 종료해요. 모델별 메모리는 [4. 발열, 전력, 리소스](#4-발열-전력-리소스)에 있어요 |
| 번역이 어색해요 | 팝업 오른쪽 위에서 엔진을 바꾸거나 **다시 번역**을 눌러요. 업계 관용구는 글자 그대로 옮기기도 해요 |

## 7. 개발

### 빌드

- **Mac 앱:** Xcode 또는 Command Line Tools(`xcode-select --install`)가 필요해요. `cd PopTranslator && ./build.sh --install`을 실행하면 빌드해서 `~/Applications`에 설치하고 실행해요. 개발 메모는 [PopTranslator/README.md](PopTranslator/README.md)에 있어요.
- **Windows 앱:** [.NET 10 SDK](https://dotnet.microsoft.com/download)가 있으면 macOS, Linux, Windows(Git Bash) 어디서나 빌드돼요. `cd PopTranslator.Windows && ./build.sh`
- **공용 코드 검사:** Windows 앱의 공용 코드(`PopTranslator.Windows/Core`: 언어 감지, 프롬프트, Ollama 호출, 모델 받기/삭제)는 OS와 관계없어서 Mac에서도 그대로 검사해요. `cd PopTranslator.Windows && ./build.sh check`
- **배포 파일 (Mac에서):** `./release.sh`를 실행하면 `release/`에 zip 3개와 `SHA256SUMS.txt`가 생겨요. Windows exe는 같은 소스면 매번 똑같은 파일(같은 해시)로 빌드돼요.
  GitHub에 올릴 때는 `gh release create v<버전> release/* --title "PopTranslator v<버전>" --notes-file <릴리스 노트>`를 써요. 바뀐 점은 [CHANGELOG.md](CHANGELOG.md)에 적어요.

### 측정 다시 하기

```bash
# 속도 측정 + (Mac) 전력·온도 기록
brew install macmon
cd experiments/bench
macmon pipe -i 1000 > results/sensors.jsonl &
~/.dotnet/dotnet run --project ../../PopTranslator.Windows/CoreCheck -- --bench --models gemma4:e2b,translategemma:4b --out results/bench.json
kill %1
python3 summarize.py results/bench.json results/sensors.jsonl
```

#### Windows PC 또는 가상머신에서

```bash
cd PopTranslator.Windows && ./build.sh tools   # dist/에 앱, 점검 도구(tools/<rid>/CoreCheck.exe), vm-test.ps1이 모여요
```

`dist` 폴더를 Windows로 옮기고 PowerShell에서 실행해요.
```powershell
powershell -ExecutionPolicy Bypass -File .\vm-test.ps1
```
1. Ollama가 없으면 설치 없이 쓰는 zip 버전을 받아 실행해요.
2. 모델을 받고, 점검과 측정을 차례로 돌려요.
3. 결과는 `results\`에 저장돼요. JSON에 1초 간격 CPU·메모리 기록(`samples`)과 구간별 요약(`resources`)이 같이 들어 있어요.

Mac의 [UTM](https://mac.getutm.app)에서 해 본다면:
- Windows 11 ARM64 ISO로 만들고 "가상화"를 켜요. 측정할 때 쓴 설정은 RAM 12 GB, CPU 6개, 디스크 80 GB예요.
- 공유 폴더는 `PopTranslator.Windows/dist`로 잡아요. UTM 게스트 도구를 설치하면 Z: 드라이브로 보여요.
- **공유 폴더는 기본적으로 50 MB가 넘는 파일을 막아요.** 앱 exe는 150 MB가 넘어서, 관리자 PowerShell에서 한 번 풀어 줘야 해요.
  ```powershell
  Set-ItemProperty HKLM:\SYSTEM\CurrentControlSet\Services\WebClient\Parameters FileSizeLimitInBytes 0xFFFFFFFF
  Restart-Service WebClient      # Z:가 끊기면: net use Z: \\localhost@9843\DavWWWRoot
  ```
- Mac의 전력과 온도도 같이 재려면, 측정하는 동안 Mac에서 `macmon pipe -i 1000 > sensors.jsonl`을 켜 두고 `python3 summarize.py results/vm-win-arm64.json sensors.jsonl`로 정리해요. 가상머신 시계는 Mac과 2초 안쪽으로 맞았어요.

벤치마크는 모델마다 이 순서로 재요.
1. 30초 쉬기 (식히기 + 기준값)
2. 첫 번역 (모델 올리기 포함)
3. 6문장 × 3회
4. 60초 연속 번역

### 폴더 구조

| 경로 | 내용 |
|---|---|
| `PopTranslator/` | Mac 앱 (Swift, AppKit + SwiftUI). 개발 메모는 [그 안의 README](PopTranslator/README.md) |
| `PopTranslator.Windows/Core/` | 언어 감지, 프롬프트, Ollama API, 설정. OS와 관계없이 동작해요 |
| `PopTranslator.Windows/App/` | Windows 앱 (WPF): Ctrl+C C 키보드 훅, 트레이, 팝업, 모델 관리 창 |
| `PopTranslator.Windows/CoreCheck/` | 공용 코드 검사와 벤치마크 (Mac에서도 실행, Windows에서는 CPU·메모리도 기록) |
| `PopTranslator.Windows/vm-test.ps1` | Windows PC나 가상머신에서 Ollama 준비 → 점검 → 측정을 한 번에 |
| `release.sh` | 배포 파일(Mac zip, Windows zip 2개, `SHA256SUMS.txt`)을 `release/`에 만들어요 |
| `experiments/` | 처음 조사할 때 쓴 실험 스크립트, 벤치마크 결과 |
| `docs/` | 조사 노트, 계획서, README 이미지(`docs/images/`) |

## 만든 계기

복사 키를 두 번 눌러 번역 창을 여는 방식은 오래전부터 있었어요.
사전 프로그램 ABBYY Lingvo는 2002년에 나온 Lingvo 8부터 **Ctrl+C+C**로 번역 창을 띄웠고([도움말](https://documentation.help/ABBYY-Lingvo8/G_trans_dif_applic.htm)),
지금도 두 번 복사하면 번역해 주는 Mac 앱 [Ditto](https://www.gingerbeardman.com/apps/ditto/) 같은 앱이 있어요.

이 편한 방식을 **내 컴퓨터 안에서, 무료로** 써 보고 싶었어요.
그래서 Ollama의 로컬 AI 모델과 Mac 내장 번역 기능으로 직접 만들어 보면 어떨까 싶어 시작한 프로젝트예요.
처음 조사한 기록은 [docs/00-research](docs/00-research/local-translator-research.md)에 있어요.

## 알려진 한계

- **Windows:** 관리자 권한으로 실행 중인 앱(예: 관리자 터미널)에서 누른 Ctrl+C는 감지하지 못해요. Windows 보안 정책이라 피할 수 없어요.
- **코드 서명과 공증이 없어요.** 그래서 처음 실행할 때 Mac은 "열리지 않음", Windows는 SmartScreen 경고가 떠요. 넘어가는 방법은 [설치](#1-설치)에 있어요.
- **Windows 버전은 Mac에서 만들고, Mac 위의 가상머신(UTM, Windows 11 ARM64)에서만 시험했어요.** 실제 Windows PC에서는 아직 시험하지 않았고, x64 exe는 한 번도 실행해 보지 않았어요(같은 코드로 빌드했어요). Windows 측정값도 GPU 없는 가상머신 기준이에요.
- **Windows 실행 파일은 .NET을 통째로 담아서 커요(150\~163 MB).** 대신 .NET을 따로 설치할 필요가 없고, 메모리는 적게 써요.
- **Apple 내장 번역은 Mac에서만 쓸 수 있어요.** Windows에는 내장 오프라인 번역 API가 없어요.
- **Ollama 모델은 한 번만 받으면 돼요.** 같은 컴퓨터의 다른 앱(예: Raycast)과 같이 써요.

## 라이선스

[MIT](LICENSE). 번역 모델은 각 모델의 라이선스를 따라요(Ollama의 모델 페이지에서 확인할 수 있어요). Ollama와 모델은 이 저장소에 들어 있지 않고, 각자 따로 설치해요.
