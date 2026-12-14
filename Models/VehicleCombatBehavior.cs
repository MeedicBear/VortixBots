using System;

namespace VortixStudios.VortixBots.Models
{
    public enum VehicleCombatBehavior
    {
        /// <summary>
        /// When hostile targets are detected or engaged, driver stops the vehicle and crew dismounts to fight on foot.
        /// </summary>
        DismountAndEngage,

        /// <summary>
        /// Continues driving along the plotted patrol route or road nodes at accelerated speed when attacked or threatened.
        /// </summary>
        DriveAway,

        /// <summary>
        /// Stays inside the vehicle while mounted turret gunners engage targets. Driver maintains mobility or standoff position.
        /// </summary>
        StayAndTurret,

        /// <summary>
        /// Steers the vehicle directly into hostile targets to run them over and deal roadkill damage.
        /// </summary>
        Ram,

        /// <summary>
        /// Stays inside the vehicle until vehicle health drops to critical levels (e.g. 25%), then all crew members bail out.
        /// </summary>
        DismountWhenDamaged
    }
}
