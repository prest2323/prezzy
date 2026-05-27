namespace AcEsp;

/// <summary>
/// AssaultCube v1.3.0.2 LockdownEdition offset constants.
///
/// Absolute addresses (assuming default image base 0x400000) come from the
/// kotae4/lab-esp-and-aimbot reference DLL (Complete Project Source Code/
/// .../CheatMain.cpp), which is verified against this specific build.
/// We store them module-relative by subtracting 0x400000.
///
/// player1   abs 0x58AC00 -> module +0x18AC00  (local player, playerent*)
/// camera1   abs 0x57E0A8 -> module +0x17E0A8  (camera physent*, not used here)
/// mvpmatrix abs 0x57DFD0 -> module +0x17DFD0  (view-projection matrix, 16 floats)
/// bots      abs 0x591FCC -> module +0x191FCC  (Vector&lt;playerent*&gt;: data,cap,count)
///
/// Within-fpsent offsets come from the playerent_wrapper layout in
/// game_definitions.h. AC's class hierarchy is:
///   physent (vtable at 0) -> dynent -> playerent (also inherits playerstate)
/// Comments in game_definitions.h document offsets that already account for
/// vtables and multiple-inheritance subobject layout (verified against the
/// CheatMain.cpp accesses).
/// </summary>
public static class Offsets
{
    public const string ModuleName = "ac_client.exe";

    private const uint ImageBase = 0x00400000;

    // Module-relative globals
    public const uint LOCAL_PLAYER = 0x0058AC00 - ImageBase; // 0x18AC00
    public const uint VIEW_MATRIX  = 0x0057DFD0 - ImageBase; // 0x17DFD0
    public const uint BOTS_VECTOR  = 0x00591FCC - ImageBase; // 0x191FCC

    // Vector<T*> layout: { T* data; int capacity; int count; }
    public const uint VEC_DATA     = 0x00;
    public const uint VEC_CAPACITY = 0x04;
    public const uint VEC_COUNT    = 0x08;

    // Within playerent (LockdownEdition). These are absolute offsets from
    // the start of the playerent object in process memory. AC's `o` (origin)
    // is actually the EYE/HEAD position; feet = o.z - eyeheight.
    public const uint FPSENT_O           = 0x0004; // vec3 origin (eye/head), after physent vtable
    public const uint FPSENT_ROTATION    = 0x0034; // vec3 rotation: x=yaw, y=pitch, z=roll
    public const uint FPSENT_PITCHVEL    = 0x0040; // float (recoil kick velocity on pitch)
    public const uint FPSENT_CANCOLLIDE  = 0x0064; // bool cancollide (physent +0x60 logical +vtable)
    public const uint FPSENT_RADIUS      = 0x004C; // float radius (half-width)
    public const uint FPSENT_EYEHEIGHT   = 0x0050; // float eyeheight (head-to-feet distance)
    public const uint FPSENT_ABOVEEYE    = 0x0058; // float aboveeye (top-of-head above eye)
    public const uint FPSENT_HEAD        = 0x03F8; // vec3 head (lazily-computed, may be (-1,-1,-1))
    public const uint FPSENT_STATE       = 0x0076; // uint8 state, in physent at +0x72 logical +vtable
    public const uint FPSENT_TEAM        = 0x030C; // int32 team
    public const uint FPSENT_NAME        = 0x0205; // char[260] name (we only read 16)

    // Playerstate subobject base at +0xE8 (own vtable at 0xE8, data at 0xEC)
    public const uint FPSENT_HEALTH      = 0x00EC; // int32 health
    public const uint FPSENT_ARMOUR      = 0x00F0; // int32 armour
    public const uint FPSENT_GUNSELECT   = 0x00FC; // int32 currently-selected weapon index
    public const uint FPSENT_AMMO        = 0x0104; // int32[9] reserve ammo per weapon
    public const uint FPSENT_MAG         = 0x0128; // int32[9] current magazine per weapon
    public const uint FPSENT_GUNWAIT     = 0x014C; // int32[9] cooldown ms per weapon

    // Per-player weapon array: weapon*[9] starting at +0x33C
    public const uint FPSENT_WEAPONS = 0x033C;

    // Inside a weapon_wrapper, the info pointer (to guninfo_wrapper)
    public const uint WEAPON_INFO_PTR = 0x000C;

    // Inside guninfo_wrapper — all int16
    public const uint GUNINFO_DAMAGE    = 0x004A;
    public const uint GUNINFO_PIERCING  = 0x004C;
    public const uint GUNINFO_RECOIL    = 0x0054;
    public const uint GUNINFO_MAXRECOIL = 0x0060;

    // Playerent's own roll/sway fields (screen tilt on recoil/movement)
    public const uint FPSENT_MAXROLL       = 0x0324;
    public const uint FPSENT_MAXROLLEFFECT = 0x0328;
    public const uint FPSENT_MOVROLL       = 0x032C;
    public const uint FPSENT_EFFROLL       = 0x0330;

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
