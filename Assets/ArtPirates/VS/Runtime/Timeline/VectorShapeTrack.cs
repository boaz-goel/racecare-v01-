using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Dudy.VectorTool;

namespace Dudy.VectorTool.Timeline
{
    /// <summary>
    /// A Timeline track that drives a VectorShapeBase component's shape.
    /// Clips on this track define target shape states; overlapping clips are blended.
    /// </summary>
    [TrackColor(0.3f, 0.6f, 1f)]
    [TrackClipType(typeof(VectorShapeClip))]
    [TrackBindingType(typeof(VectorShapeBase))]
    public class VectorShapeTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<VectorShapeMixerBehaviour>.Create(graph, inputCount);
        }
    }
}
