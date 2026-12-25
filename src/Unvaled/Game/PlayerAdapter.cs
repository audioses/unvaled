using UnityEngine;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    /// <summary>The player state that RunSnapshot restores and ConvertSaveToGame does not (ARCHITECTURE §8 step 4).</summary>
    internal struct EnableFlags
    {
        public bool Sword, Shield, Bow, FireSword, FireWall, Invincible, DisableMove;
    }

    internal static class PlayerAdapter
    {
        /// <summary>HitPoints has a private setter; clamped to 1..MaxHitPoints.</summary>
        public static void SetHitPoints(int hp)
        {
            Player p = PlayerManager.Player;
            G.PlayerHitPointsSetter.Invoke(p, new object[] { Mathf.Clamp(hp, 1, p.MaxHitPoints) });
        }

        /// <summary>Seconds of flame sword left; 0 when unlit or outside Combat control.</summary>
        public static float FlameSecondsLeft()
        {
            var s = PlayerManager.Player.CurrentState as CombatPlayerState;
            return s ? G.Get<float>(G.CombatFlameTimer, s) : 0f;
        }

        /// <summary>Seconds until a cast fire wall burns (DamageDelay, 1 s); 0 when none is waiting.</summary>
        public static float FireWallQueueSeconds()
        {
            var s = PlayerManager.Player.CurrentState as CombatPlayerState;
            return s ? G.Get<float>(G.CombatFireWallQueue, s) : 0f;
        }

        /// <summary>
        /// Drops a fire wall still waiting to burn (its damage lands DamageDelay after the cast). The timer only runs in
        /// Combat control and EnterState never resets it, so a wall cast as a wave ends would burn the next wave.
        /// </summary>
        public static void ClearFireWallQueue()
        {
            var s = PlayerManager.Player.CurrentState as CombatPlayerState;
            if (s) G.Set(G.CombatFireWallQueue, s, 0f);
        }

        /// <summary>
        /// Ends a draw left open when Hunting control ends (its ExitState is empty): the Draw creak stops, and the held
        /// time is cleared so the next volley's first draw takes its full DrawThreshold.
        /// </summary>
        public static void StopBowDraw(HuntingPlayerState s)
        {
            if (!s) return;
            WeaponRangedStatsPlayer bow = PlayerManager.Player.WeaponRangedStats;
            if (bow) SoundManager.StopSound(bow.Draw, s.GetInstanceID());
            G.Set(G.HuntingDrawTimer, s, 0f);
        }

        /// <summary>Keeps the bow from starting a draw for a moment (its reload timer gates the draw key).</summary>
        public static void HoldBow(HuntingPlayerState s)
        {
            if (s) G.Set(G.HuntingBowCooldown, s, 0.1f);
        }

        /// <summary>A sword key held as the sword comes out swings only once it is let go and pressed again, as after a swing.</summary>
        public static void HoldSwordUntilReleased()
        {
            var s = PlayerManager.Player.CurrentState as CombatPlayerState;
            if (s) G.Set(G.CombatAttackReset, s, true);
        }

        /// <summary>
        /// Open ground from the player along <paramref name="dir"/>, up to <paramref name="max"/> m: the distance to the
        /// first wall the game's own movement check would stop at (Player._wallLayer, 1 m up, as UpdateMovement casts).
        /// </summary>
        public static float ClearDistance(Vector3 dir, float max)
        {
            Player p = PlayerManager.Player;
            RaycastHit hit;
            return Physics.Raycast(Vector3.up + p.transform.position, dir, out hit, max, G.Get<LayerMask>(G.PlayerWallLayer, p)) ? hit.distance : max;
        }

        /// <summary>The player's arrow in flight (the game's pool), or null. The bow's reload outlasts an arrow's flight.</summary>
        public static WeaponProjectile ArrowInFlight()
        {
            ProjectileManager m = ProjectileManager.Instance;
            WeaponProjectile[] arrows = m ? G.Get<WeaponProjectile[]>(G.ProjectileArrows, m) : null;
            if (arrows == null) return null;
            foreach (WeaponProjectile a in arrows)
                if (a && a.inUse && a.Owner == PlayerManager.Player) return a;
            return null;
        }

        /// <summary>
        /// Walks the player to <paramref name="dest"/> in Cinema control with their own steps, setting exactly what
        /// EventMovePlayer sets (its defaults). <paramref name="dest"/> must outlive the walk: StopWalk first.
        /// </summary>
        public static void WalkTo(Transform dest)
        {
            Player.CinemaMoveRequest m = PlayerManager.Player.CinemaMove;
            m.MaxMoveSpeed = 2f;
            m.CurrentSpeed = 0f;
            m.RotateSpeed = 70f;
            m.StepDistance = 0.7f;
            m.MoveType = Character.eMoveType.Walk;
            m.Destination = dest;
            m.Request = true;
        }

        /// <summary>As WalkTo, running: the game's run steps (a rush's move to a new place).</summary>
        public static void RunTo(Transform dest)
        {
            WalkTo(dest);
            PlayerManager.Player.CinemaMove.MaxMoveSpeed = 4f;
            PlayerManager.Player.CinemaMove.MoveType = Character.eMoveType.Run;
        }

        public static void StopWalk() => PlayerManager.Player.CinemaMove.Request = false;

        /// <summary>A WalkTo is still under way: CinemaPlayerState clears the request when the player stops at the destination.</summary>
        public static bool Walking => PlayerManager.Player.CinemaMove.Request;

        public static void Place(Vector3 pos, Quaternion rot) => PlayerManager.Player.Teleport(pos, rot);


        public static EnableFlags ReadEnable()
        {
            Player p = PlayerManager.Player;
            return new EnableFlags
            {
                Sword = p.enableSword, Shield = p.enableShield, Bow = p.enableBow,
                FireSword = p.enableFireSword, FireWall = p.enableFireWall,
                Invincible = p.Invincible, DisableMove = p.DisableMove,
            };
        }

        public static void WriteEnable(EnableFlags f)
        {
            Player p = PlayerManager.Player;
            p.enableSword = f.Sword;
            p.enableShield = f.Shield;
            p.enableBow = f.Bow;
            p.enableFireSword = f.FireSword;
            p.enableFireWall = f.FireWall;
            p.Invincible = f.Invincible;
            p.DisableMove = f.DisableMove;
        }
    }
}
