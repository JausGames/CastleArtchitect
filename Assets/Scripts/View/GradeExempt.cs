using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// The render layer of objects that keep their own colour when a state's whole-frame grade is applied (art bible
    /// 2.5, 4.4): walkers and damage / Kiln Core marks. While a state with <c>grade_exempt</c> is shown, a RenderObjects
    /// renderer feature draws this layer a second time after post-processing (story 009a). The layer index is unnamed
    /// in the project settings.
    /// </summary>
    public static class GradeExempt
    {
        /// <summary>Unity layer index used for exempt objects.</summary>
        public const int Layer = 8;

        /// <summary>Layer mask of <see cref="Layer"/>.</summary>
        public const int Mask = 1 << Layer;

        /// <summary>Name of the RenderObjects renderer feature that redraws the layer after post-processing.</summary>
        public const string FeatureName = "GradeExemptObjects";

        /// <summary>Put an object and all its children on the exempt layer.</summary>
        public static void Assign(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }
    }
}
