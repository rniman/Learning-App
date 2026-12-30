# Learning App

과목별 진도와 다음 과제를 한눈에 보는 Windows 학습 서재입니다. 과목 폴더의 Markdown 문서를 읽고, Codex를 연결하면 선택한 과목에서 수업을 이어갈 수 있습니다.

**[최신 버전 다운로드](https://github.com/rniman/Learning-App/releases/latest)** · [Windows x64 ZIP 바로 받기 (v1.0.1)](https://github.com/rniman/Learning-App/releases/download/v1.0.1/Learning-1.0.1-win-x64.zip) · [사용 안내](Library/사용%20안내.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/learning-dark.png">
  <img src="docs/screenshots/learning-light.png" alt="Learning 실행 화면. 왼쪽에는 과목별 진도가, 오른쪽에는 선택한 Python 기초 과목의 진도 30%, 다음 과제와 수업 메모가 보입니다.">
</picture>

*실행 화면에는 예시 과목 두 개와 메모를 추가했습니다. 배포본에는 [Sample · Python 기초](courses/Sample/README.md) 한 과목이 들어 있습니다.*

## 설치와 실행

1. Windows x64에서 [최신 릴리스](https://github.com/rniman/Learning-App/releases/latest)의 **Assets** 목록 중 `Learning-…-win-x64.zip`을 받습니다.
2. 쓰기 가능한 새 폴더에 ZIP 전체를 풀고 `Learning.exe`를 실행합니다. `Library` 폴더는 실행 파일과 함께 두세요.
3. 런타임 설치 안내가 나오면 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)를 설치합니다.

Python과 Codex 없이도 서재를 사용할 수 있습니다.

## 소스에서 실행

.NET 10을 빌드할 수 있는 SDK와 PowerShell 7을 설치하고 저장소 루트에서 다음 명령을 실행합니다.

```powershell
dotnet publish ./Library/Source/Learning -c Release -p:InstallLearning=true
./Learning.exe
```

[앱 빌드와 데이터 형식](Library/README.md) · [라이선스 검토](Library/라이선스.md)

## 과목 관리

**과목 추가**로 빈 폴더를 만드세요. [Sample](courses/Sample/README.md)의 형식으로 과목 README를 작성하거나 **Codex에서 설계**를 이용할 수 있습니다. **F5**를 누르면 문서에서 진도와 다음 과제를 다시 읽습니다. 표지, 순서, 표시 이름과 메모는 앱에서 변경할 수 있습니다.

개인 학습에는 압축을 푼 별도 실행 폴더를 권장합니다. 소스 저장소는 예제 문서 네 개와 표지만 관리합니다. Sample을 직접 바꾸면 해당 변경도 Git에 표시됩니다.

## 라이선스

자체 코드, 문서, 예제와 그래픽은 [MIT](LICENSE)로 제공합니다. [제3자 고지](Library/Source/Learning/THIRD-PARTY-NOTICES.txt)를 함께 보존하세요. 이 앱은 OpenAI 또는 Python Software Foundation의 공식 제품이 아닙니다.
