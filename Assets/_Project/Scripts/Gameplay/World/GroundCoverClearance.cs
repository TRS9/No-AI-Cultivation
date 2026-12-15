using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.World
{
    /// <summary>A projected footprint clears grass under decks and rest shelters.</summary>
    public sealed class GroundCoverClearance : MonoBehaviour
    {
        [UnityEngine.Serialization.FormerlySerializedAs("size")]
        [SerializeField] private Vector2 _size = new Vector2(4, 10);
        public Vector2 size { get => _size; set => _size = value; }
        void OnEnable()
        {
            var x=transform.right*size.x;var z=transform.forward*size.y;
            var extent=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(z.x),2000,Mathf.Abs(x.z)+Mathf.Abs(z.z));
            PainterlyMeadow.RegisterFootprint(transform,new Bounds(transform.position,extent));
        }
        void OnDisable() => PainterlyMeadow.RemoveWorkshop(transform);
    }
}
