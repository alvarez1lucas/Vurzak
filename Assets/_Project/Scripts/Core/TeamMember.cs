using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// Define de qué lado está una entidad. Es la pieza que habilita el PvP.
    public class TeamMember : MonoBehaviour
    {
        [SerializeField] private TeamId team = TeamId.Neutral;

        public static readonly List<TeamMember> All = new List<TeamMember>();

        public TeamId Team { get => team; set => team = value; }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public static bool AreHostile(TeamMember a, TeamMember b)
        {
            return a != null && b != null
                && a.team != TeamId.Neutral && b.team != TeamId.Neutral
                && a.team != b.team;
        }
    }
}