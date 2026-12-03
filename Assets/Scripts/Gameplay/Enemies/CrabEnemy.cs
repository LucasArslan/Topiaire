using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Rôdeur : marche vers le robot où qu'il soit sur la planète ; à portée, il se cabre et rugit (alerte) puis charge
    /// en accélérant. Plus lent que le robot : on le sème, on le saute, ou on l'attire dans l'axe d'un forage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrabEnemy : EnemyBase
    {
        protected override void Move(float dt, PlayerController player)
        {
            Track(player);
            if (IsAlerted) return;
            Walk(dt, IsChasing ? Config.enemyRushFactor : 1f);
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            if (visual == null) return;
            // Frémit pendant l'alerte ; penché et immobile quand il est sonné.
            float angle = IsStunned ? 8f : IsAlerted ? 3f * Mathf.Sin(Time.time * 40f) : 0f;
            visual.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
