using UnityEngine;

namespace FitBeasts.Encounters
{
    /// <summary>Creature models for menus and AR, indexed like ContentDb.All. Lives in Resources so every scene can use it.</summary>
    [CreateAssetMenu(menuName = "FitBeasts/Creature Model Set")]
    public sealed class CreatureModelSet : ScriptableObject
    {
        public GameObject[] models; public Vector3[] rotations;
        static CreatureModelSet _i; public static CreatureModelSet Instance => _i ? _i : (_i = Resources.Load<CreatureModelSet>("CreatureModels"));
        public GameObject Model(int i) => models != null && i >= 0 && i < models.Length ? models[i] : null;
        public Quaternion Rotation(int i) => rotations != null && i >= 0 && i < rotations.Length ? Quaternion.Euler(rotations[i]) : Quaternion.identity;
    }
}
