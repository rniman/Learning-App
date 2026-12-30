# 개발과 배포

Windows x64용 .NET 10 WPF 앱입니다. [사용 안내](사용%20안내.md) · [라이선스 검토](라이선스.md)

## 데이터

- `courses/<과목>/README.md`의 첫 줄부터 YAML을 읽습니다. [Sample](../courses/Sample/README.md)에 전체 예시가 있습니다. README가 없으면 **준비 중**, 필수 정보에 문제가 있으면 **정보 확인 필요**로 표시합니다.
- `title`을 생략하면 첫 H1을 사용합니다. `status`는 `planned`, `active`, `paused`, `completed` 중 하나입니다.
- `progress`는 `{ type: count, completed: 3, total: 10 }`, `{ type: percent, value: 30 }`, `{ type: unknown }`을 지원합니다. 백분율과 미정에는 `label`을 추가할 수 있습니다.
- `schedule`은 `{ type: ongoing }`, `{ type: unspecified }`, `{ type: deadline, deadline: YYYY-MM-DD }` 중 하나입니다. `goal`, `last`, `next`, `duration`은 선택 항목입니다.
- `Data/library.json`은 순서, 표시 이름, 표지 연결을 저장합니다. `Data/settings.json`은 PC별 설정입니다. `Image/`에 과목 폴더명과 같은 이름의 이미지가 없으면 앱의 기본 표지를 사용합니다. 사용자가 가져온 표지는 별도 사본으로 저장됩니다.

## 빌드와 테스트

저장소 루트에서 PowerShell 7과 .NET SDK를 사용합니다. 실행 파일 교체 전에는 Learning을 종료합니다.

```powershell
dotnet build ./Library/Source/Learning.slnx -c Release
dotnet test ./Library/Source/Learning.Tests -c Release --no-build
dotnet publish ./Library/Source/Learning -c Release --no-build -p:InstallLearning=true
dotnet list ./Library/Source/Learning.slnx package --vulnerable --include-transitive
```

기본 테스트는 실제 휴지통과 Codex 실행을 생략합니다. 필요할 때만 현재 PowerShell 세션에서 `$env:LEARNING_TEST_RECYCLE = '1'` 또는 `$env:LEARNING_TEST_CODEX_APP = '1'`을 설정하세요. [연결 점검 도구](Source/CodexProbe/)의 기본 모드는 채팅을 열지 않습니다.

## 배포 ZIP

```powershell
pwsh -File ./Library/Source/Publish-Learning.ps1
```

빌드·테스트 후 별도 폴더에 게시합니다. 실행 파일, DLL, 고지, 사용 지침, Sample 문서와 표지만 묶고 파일 목록과 해시를 검증합니다. 결과물과 SHA-256 파일은 `Library/Release/`에 생성됩니다.

[Sample 검사 목록](Source/Sample.sha256)은 개인 진도가 예제에 섞이는 것을 막습니다. 예제를 의도적으로 바꿀 때만 공개해도 되는지 검토한 뒤 해당 SHA-256 값을 갱신하세요. 문서는 UTF-8, LF로 저장합니다.
