namespace AcEsp;

/// <summary>
/// AssaultCube 1.3.0.2 offset constants.
///
/// Module-relative offsets (relative to ac_client.exe base) and within-struct
/// field offsets for `fpsent` (player struct in AC src/fpsgame/fpsent.h and game.h).
///
/// Cross-references:
/// LOCAL_PLAYER  -> AC src/fpsgame/game.h:        extern fpsent *player1;
/// ENTITY_LIST   -> AC src/fpsgame/game.h:        extern vector&lt;fpsent *&gt; players;
/// NUM_PLAYERS   -> count companion of players vector
/// VIEW_MATRIX   -> AC src/engine/rendergl.cpp:   glmatrixf mvpmatrix
/// FPSENT_POS    -> AC src/fpsgame/fpsent.h:      vec head
/// FPSENT_HEALTH -> AC src/fpsgame/fpsent.h:      int health
/// FPSENT_TEAM   -> AC src/fpsgame/fpsent.h:      int team
/// FPSENT_STATE  -> AC src/fpsgame/fpsent.h:      int state
/// FPSENT_NAME   -> AC src/fpsgame/fpsent.h:      char name[]
/// </summary>
public static class Offsets
{
    public const string ModuleName = "ac_client.exe";

    // Module-relative (ac_client.exe + X)
    public const uint LOCAL_PLAYER = 0x0017E0A8;
    public const uint ENTITY_LIST  = 0x0018AC04;
    public const uint NUM_PLAYERS  = 0x0018AC0C;
    public const uint VIEW_MATRIX  = 0x0017DFD0;

    // Within fpsent
    public const uint FPSENT_POS    = 0x0004;
    public const uint FPSENT_HEALTH = 0x0110;
    public const uint FPSENT_TEAM   = 0x0118;
    public const uint FPSENT_STATE  = 0x011C;
    public const uint FPSENT_NAME   = 0x0205;

    // fpsent::state values (AC source: ents.h)
    public const int CS_ALIVE    = 0;
    public const int CS_DEAD     = 1;
    public const int CS_SPAWNING = 2;
    public const int CS_LAGGED   = 3;
    public const int CS_EDITING  = 4;
    public const int CS_SPECTATE = 5;

    public const int HealthMax = 200;
    public const int NumPlayersMax = 32;
}
