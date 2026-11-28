using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// D9.9 breakable-fence route: the fence blocks the lane until a rider hits it with speed, then it falls away.
    /// AI and the player use the same rule. Visual only after it breaks; the lane keeps its collider.
    /// </summary>
    public class BreakableFence : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<BreakableFence> All =
            new System.Collections.Generic.List<BreakableFence>();
        public float BreakSpeed = 8f;
        public bool Broken { get; private set; }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnCollisionEnter(Collision c)
        {
            if (Broken) return;
            var board = c.collider.GetComponent<BoardController>();
            if (board != null && board.Speed >= BreakSpeed) Break();
        }

        void OnTriggerEnter(Collider c)
        {
            if (Broken) return;
            var board = c.GetComponent<BoardController>();
            if (board != null && board.Speed >= BreakSpeed) Break();
        }

        public void Break()
        {
            if (Broken) return;
            Broken = true;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
    }
}
