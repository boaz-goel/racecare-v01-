using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Dudy.VectorTool.Timeline
{
    /// <summary>
    /// A Timeline clip that holds a reference to a VectorShape state.
    /// When played, the track's mixer blends between clip shapes.
    /// </summary>
    [Serializable]
    public class VectorShapeClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField]
        private VectorShapeBehaviour template = new VectorShapeBehaviour();

        public VectorShape TemplateShape
        {
            get => template.templateShape;
            set => template.templateShape = value;
        }

        public ClipCaps clipCaps => ClipCaps.Blending | ClipCaps.Extrapolation;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<VectorShapeBehaviour>.Create(graph, template);
            var behaviour = playable.GetBehaviour();
            behaviour.CachePoints();
            return playable;
        }
    }
}
