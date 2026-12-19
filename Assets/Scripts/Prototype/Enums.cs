namespace CustomTower
{
    /// <summary>포대의 공격 방식.</summary>
    public enum AttackKind
    {
        Single, // 단일 대상 투사체 (석궁, 발리스타, 창공 노포)
        Splash, // 착탄 지점 폭발 (투석기, 유성 제단)
        Cone,   // 전방 부채꼴 지속 방사 (용두 분사구)
        Line,   // 고정 방향으로 우뢰탄 발사: 일직선 관통, 사거리 끝에서 소멸 (우뢰포)
        Summon  // 가디언 소환 (소환고리)
    }

    /// <summary>속성석이 거는 효과.</summary>
    public enum ElementKind
    {
        None,        // 무속성
        Web,         // 거미줄: 감속
        Fire,        // 화염: 맞힌 피해의 일정 비율을 초당 추가 피해 (방어막 무시)
        Poison,      // 독: 초당 고정 피해
        ArmorPierce, // 철갑: 방어막 무시
        Lightning    // 번개: 주변 적에게 연쇄
    }

    public enum ShieldKind { None, Light, Heavy }

    public enum PartCategory { Body, Turret, Element }

    /// <summary>Test: 개발자용. 골드·생명력 무한, 적 종류를 골라 소환, 타워를 언제든 바꿀 수 있다.</summary>
    public enum GameMode { Infinite, Roguelike, Test }

    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>게임 진행 단계.</summary>
    public enum Phase
    {
        Menu,     // 모드·난이도 선택
        Prep,     // 정비 페이즈: 건설 목록 수정, 판매, 수리, 부품 교체
        Combat,   // 웨이브 전투: 건설 목록으로만 건설
        Rest,     // 웨이브 사이 휴식 (무한 모드): 수리만
        Upgrade,  // 로그라이크 강화 선택
        GameOver,
        Victory
    }
}
