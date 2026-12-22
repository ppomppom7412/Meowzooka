# 전투 알파 실행 방법

1. Unity 6000.7.1f1에서 기존 SampleScene 또는 AudioListener가 하나 있는 테스트 씬을 연다.
2. 빈 GameObject를 만들고 BattleBootstrap 컴포넌트를 추가한 후 Play를 누른다. 씬에 이 컴포넌트를 하나만 둔다.
3. Player와 Monsters를 비워 두면 20장 예제 덱과 두 상대가 준비된다. 사운드가 없으면 짧은 합성음을 사용한다. 화면에서 양측 상태와 현재 슬롯을 확인한다. 마지막 전투 결과 화면의 Restart는 같은 시드로 다시 시작한다.
4. 배속 슬라이더는 1~2배다. 다음 라운드 예약부터 반영한다. 몬스터의 마지막 탄 이후에는 다음 라운드가 이미 예약되어 한 라운드 뒤에 반영될 수 있다. 기본 설정은 60 BPM과 30라운드 제한이다.

## 커스텀 데이터

- Project 창의 Create → Meowzooka → Card에서 카드를 만든다. 일반탄은 Projectile 체크와 Damage Percent 100, 연사탄은 Projectile 체크와 Extra Draws 1, Damage Percent 50을 사용한다. 불발탄은 Blank만 선택한다.
- Next Shot Percent는 다음 직접 발사의 추가 피해율, Attack Bonus와 Turns는 공격력 증가량과 유지 턴이다. Buff와 Shield 등은 효과 수치에서 태그를 자동 생성한다. Special은 대표 분류를 지정한다. 고유 특수 로직은 별도 ICardEffect 구현이 필요하다.
- Create → Meowzooka → Fighter에서 Deck 20칸을 채운다. 같은 카드 에셋을 여러 칸에 배치할 수 있다. Player와 Monsters에 연결한다.
- Bootstrap의 Icons에 Icon Id와 Sprite를, Sounds에 최종 키와 Draw, Fire 클립을 등록한다. 예를 들어 바주카 2번의 기본 연사탄은 2003이다. 중복 키를 사용하지 않는다. 짧은 효과음은 Preload Audio Data 사용을 권장한다.

## 테스트

Window → General → Test Runner의 EditMode에서 Meowzooka.Tests를 실행한다. 전투 규칙과 시간 처리는 수동 시계로 검증한다. Unity의 실제 오디오 출력, 기기 일시정지와 복귀, UI 가독성은 에디터와 Android에서 따로 확인한다. 디버그 화면은 IMGUI를 사용한다.

구현 위치는 Assets/_Project 아래 Domain(덱과 효과), Application(전투 상태와 타임라인), Unity(데이터 에셋, 사운드, 화면), Tests(전투 테스트)다. 자세한 규칙은 [전투 설계서](CombatAlpha.md)를 참고한다.
