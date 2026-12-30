# Learning App

Windows에서 과목별 표지와 진도, 다음 과제를 한 화면에 모아 보는 학습 서재입니다. 과목 폴더의 Markdown 문서를 그대로 읽습니다. Codex를 연결하면 과목에 맞는 작업 폴더와 수업 초안을 준비할 수 있습니다.

[사용 안내](Library/사용%20안내.md) · [앱 빌드와 데이터 형식](Library/README.md) · [라이선스 검토](Library/라이선스.md)

## 처음 열면

<img src="Library/Image/Sample.png" alt="반복문을 표현한 Sample 과목 표지" width="320">

**[Sample · Python 기초](courses/Sample/README.md)** 는 10회 중 3회를 마친 가상의 예제입니다. 카드를 열어 진행률 30%와 다음 과제인 ‘반복문으로 구구단 만들기’를 확인하세요. Python과 Codex 없이도 서재를 사용할 수 있습니다.

## 실행

Windows x64와 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)가 필요합니다.

- ZIP을 받았다면 쓰기 가능한 새 폴더에 전부 풀고 `Learning.exe`를 실행합니다.
- 소스에서 실행하려면 .NET 10을 빌드할 수 있는 SDK와 PowerShell 7을 설치하고 저장소 루트에서 다음 명령을 실행합니다.

```powershell
dotnet publish ./Library/Source/Learning -c Release -p:InstallLearning=true
./Learning.exe
```

## 과목 관리

**과목 추가**로 빈 폴더를 만드세요. [Sample](courses/Sample/README.md)의 형식으로 과목 README를 작성하거나 **Codex에서 설계**를 이용할 수 있습니다. **F5**를 누르면 문서에서 진도와 다음 과제를 다시 읽습니다. 표지, 순서, 표시 이름과 메모는 앱에서 변경할 수 있습니다.

개인 학습에는 압축을 푼 별도 실행 폴더를 권장합니다. 소스 저장소는 예제 문서 네 개와 표지만 관리합니다. Sample을 직접 바꾸면 해당 변경도 Git에 표시됩니다.

## 라이선스

자체 코드, 문서, 예제와 그래픽은 [MIT](LICENSE)로 제공합니다. [제3자 고지](Library/Source/Learning/THIRD-PARTY-NOTICES.txt)를 함께 보존하세요. 이 앱은 OpenAI 또는 Python Software Foundation의 공식 제품이 아닙니다.
