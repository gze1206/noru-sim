# 패키지 준비

`Noru.Sim`과 `Noru.Sim.Xunit`은 같은 안정 버전을 사용한다. 기본 버전은 `0.1.0`이다. 패키지 스크립트는 `major.minor.patch` 형식만 받는다. 운영자는 버전을 변경할 때 두 패키지를 함께 생성한다.

```powershell
pwsh -NoProfile -File scripts/test-pack.ps1
pwsh -NoProfile -File scripts/pack.ps1 -Version 0.1.0 -OutputDirectory artifacts/packages
```

스크립트는 nupkg 두 개와 각 SHA-256 파일을 만든다. `package artifacts` 워크플로는 수동 실행만 허용한다. 워크플로는 패키지와 해시를 Actions 아티팩트로 저장한다. 워크플로는 GitHub Release를 만들지 않는다. 운영자는 아티팩트와 해시를 검토한 뒤 공개 Release 게시를 별도로 결정한다. nuget.org 게시 절차는 없다.
