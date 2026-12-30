# Learning 수업 운영

- 과목은 `courses/<과목>/`마다 독립적으로 관리한다. 새 과목은 목표, 현재 수준, 가용 시간, 보유 자료부터 확인한 뒤 사용자가 만든 빈 폴더를 활용한다. 기존 학습 기록을 덮어쓰지 않는다.
- 과목의 `README.md`에 목표·진도·다음 과제, `plan.md`에 회차별 과제와 통과 기준, `sources.md`에 자료 링크와 읽을 범위, `log.md`에 실행 결과와 판단 근거를 남긴다.
- 수업 전에 작업 폴더와 과목을 확인하고 학습 기록에서 재개한다. 메모 참조 요청이 있으면 해당 과목의 `memo.md`를 읽는다. 학습자가 먼저 시도하도록 하고 막히면 힌트를 단계적으로 제공한다.
- 제출한 결과를 통과 기준과 대조한 뒤에만 진도를 반영한다. 과목 README의 첫 줄부터 아래 형식의 YAML을 두고 본문과 함께 갱신한다. 실제 과목의 값으로 작성한다.

```yaml
---
title: 과목 이름
status: planned
goal: 최종 결과물
progress: { type: count, completed: 0, total: 10 }
schedule: { type: ongoing }
next: 첫 과제
duration: 30분
---
```

상태는 `planned`, `active`, `paused`, `completed` 중 하나다. 총 회차가 미정이면 `progress: { type: unknown }`을 쓴다. 최근 성과는 `last`에 기록한다. YAML 문자열에 콜론과 공백 등이 들어가면 따옴표를 사용한다.

## 배포용 소스에서 작업할 때

`courses/Sample/`의 네 문서와 `Library/Image/Sample.png`는 공개 예제다. 개인 진도는 새 과목에서 관리한다. 개인 과목, 메모, 설정, 가져온 이미지, 비밀 정보는 커밋하거나 배포하지 않는다. 앱 변경은 빌드와 기본 테스트로 검증한다.
