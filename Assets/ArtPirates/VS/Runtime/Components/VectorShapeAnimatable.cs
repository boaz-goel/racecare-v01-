using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Holds flattened shape point data that can be keyframed via Unity's Animation system.
    /// Uses individual named float fields instead of arrays because Unity's animation binding
    /// cannot resolve array element property paths. Supports up to 32 points.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    public class VectorShapeAnimatable : MonoBehaviour
    {
        public const int MaxPoints = 32;

        [SerializeField] private int pointCount;

        // Position X (p0x..p31x)
        [SerializeField] float p0x, p1x, p2x, p3x, p4x, p5x, p6x, p7x;
        [SerializeField] float p8x, p9x, p10x, p11x, p12x, p13x, p14x, p15x;
        [SerializeField] float p16x, p17x, p18x, p19x, p20x, p21x, p22x, p23x;
        [SerializeField] float p24x, p25x, p26x, p27x, p28x, p29x, p30x, p31x;

        // Position Y
        [SerializeField] float p0y, p1y, p2y, p3y, p4y, p5y, p6y, p7y;
        [SerializeField] float p8y, p9y, p10y, p11y, p12y, p13y, p14y, p15y;
        [SerializeField] float p16y, p17y, p18y, p19y, p20y, p21y, p22y, p23y;
        [SerializeField] float p24y, p25y, p26y, p27y, p28y, p29y, p30y, p31y;

        // In Tangent X
        [SerializeField] float i0x, i1x, i2x, i3x, i4x, i5x, i6x, i7x;
        [SerializeField] float i8x, i9x, i10x, i11x, i12x, i13x, i14x, i15x;
        [SerializeField] float i16x, i17x, i18x, i19x, i20x, i21x, i22x, i23x;
        [SerializeField] float i24x, i25x, i26x, i27x, i28x, i29x, i30x, i31x;

        // In Tangent Y
        [SerializeField] float i0y, i1y, i2y, i3y, i4y, i5y, i6y, i7y;
        [SerializeField] float i8y, i9y, i10y, i11y, i12y, i13y, i14y, i15y;
        [SerializeField] float i16y, i17y, i18y, i19y, i20y, i21y, i22y, i23y;
        [SerializeField] float i24y, i25y, i26y, i27y, i28y, i29y, i30y, i31y;

        // Out Tangent X
        [SerializeField] float o0x, o1x, o2x, o3x, o4x, o5x, o6x, o7x;
        [SerializeField] float o8x, o9x, o10x, o11x, o12x, o13x, o14x, o15x;
        [SerializeField] float o16x, o17x, o18x, o19x, o20x, o21x, o22x, o23x;
        [SerializeField] float o24x, o25x, o26x, o27x, o28x, o29x, o30x, o31x;

        // Out Tangent Y
        [SerializeField] float o0y, o1y, o2y, o3y, o4y, o5y, o6y, o7y;
        [SerializeField] float o8y, o9y, o10y, o11y, o12y, o13y, o14y, o15y;
        [SerializeField] float o16y, o17y, o18y, o19y, o20y, o21y, o22y, o23y;
        [SerializeField] float o24y, o25y, o26y, o27y, o28y, o29y, o30y, o31y;

        // Position Z (p0z..p31z)
        [SerializeField] float p0z, p1z, p2z, p3z, p4z, p5z, p6z, p7z;
        [SerializeField] float p8z, p9z, p10z, p11z, p12z, p13z, p14z, p15z;
        [SerializeField] float p16z, p17z, p18z, p19z, p20z, p21z, p22z, p23z;
        [SerializeField] float p24z, p25z, p26z, p27z, p28z, p29z, p30z, p31z;

        [SerializeField] private PointMode[] pointModes = new PointMode[MaxPoints];

        private VectorShape _runtimeShape;
        private VectorShape _originalShape;
        private readonly List<ShapePoint> _applyCache = new List<ShapePoint>(MaxPoints);

        public int PointCount => pointCount;
        public static bool SuppressApply { get; set; }

        #region Field Accessor Tables

        private float[] _pxRef, _pyRef, _pzRef, _ixRef, _iyRef, _oxRef, _oyRef;

        private void BuildAccessors()
        {
            _pxRef = new float[MaxPoints];
            _pyRef = new float[MaxPoints];
            _pzRef = new float[MaxPoints];
            _ixRef = new float[MaxPoints];
            _iyRef = new float[MaxPoints];
            _oxRef = new float[MaxPoints];
            _oyRef = new float[MaxPoints];
        }

        private void ReadFields()
        {
            if (_pxRef == null || _pxRef.Length < MaxPoints || _pzRef == null) BuildAccessors();
            _pxRef[0]=p0x; _pxRef[1]=p1x; _pxRef[2]=p2x; _pxRef[3]=p3x;
            _pxRef[4]=p4x; _pxRef[5]=p5x; _pxRef[6]=p6x; _pxRef[7]=p7x;
            _pxRef[8]=p8x; _pxRef[9]=p9x; _pxRef[10]=p10x; _pxRef[11]=p11x;
            _pxRef[12]=p12x; _pxRef[13]=p13x; _pxRef[14]=p14x; _pxRef[15]=p15x;
            _pxRef[16]=p16x; _pxRef[17]=p17x; _pxRef[18]=p18x; _pxRef[19]=p19x;
            _pxRef[20]=p20x; _pxRef[21]=p21x; _pxRef[22]=p22x; _pxRef[23]=p23x;
            _pxRef[24]=p24x; _pxRef[25]=p25x; _pxRef[26]=p26x; _pxRef[27]=p27x;
            _pxRef[28]=p28x; _pxRef[29]=p29x; _pxRef[30]=p30x; _pxRef[31]=p31x;

            _pyRef[0]=p0y; _pyRef[1]=p1y; _pyRef[2]=p2y; _pyRef[3]=p3y;
            _pyRef[4]=p4y; _pyRef[5]=p5y; _pyRef[6]=p6y; _pyRef[7]=p7y;
            _pyRef[8]=p8y; _pyRef[9]=p9y; _pyRef[10]=p10y; _pyRef[11]=p11y;
            _pyRef[12]=p12y; _pyRef[13]=p13y; _pyRef[14]=p14y; _pyRef[15]=p15y;
            _pyRef[16]=p16y; _pyRef[17]=p17y; _pyRef[18]=p18y; _pyRef[19]=p19y;
            _pyRef[20]=p20y; _pyRef[21]=p21y; _pyRef[22]=p22y; _pyRef[23]=p23y;
            _pyRef[24]=p24y; _pyRef[25]=p25y; _pyRef[26]=p26y; _pyRef[27]=p27y;
            _pyRef[28]=p28y; _pyRef[29]=p29y; _pyRef[30]=p30y; _pyRef[31]=p31y;

            _ixRef[0]=i0x; _ixRef[1]=i1x; _ixRef[2]=i2x; _ixRef[3]=i3x;
            _ixRef[4]=i4x; _ixRef[5]=i5x; _ixRef[6]=i6x; _ixRef[7]=i7x;
            _ixRef[8]=i8x; _ixRef[9]=i9x; _ixRef[10]=i10x; _ixRef[11]=i11x;
            _ixRef[12]=i12x; _ixRef[13]=i13x; _ixRef[14]=i14x; _ixRef[15]=i15x;
            _ixRef[16]=i16x; _ixRef[17]=i17x; _ixRef[18]=i18x; _ixRef[19]=i19x;
            _ixRef[20]=i20x; _ixRef[21]=i21x; _ixRef[22]=i22x; _ixRef[23]=i23x;
            _ixRef[24]=i24x; _ixRef[25]=i25x; _ixRef[26]=i26x; _ixRef[27]=i27x;
            _ixRef[28]=i28x; _ixRef[29]=i29x; _ixRef[30]=i30x; _ixRef[31]=i31x;

            _iyRef[0]=i0y; _iyRef[1]=i1y; _iyRef[2]=i2y; _iyRef[3]=i3y;
            _iyRef[4]=i4y; _iyRef[5]=i5y; _iyRef[6]=i6y; _iyRef[7]=i7y;
            _iyRef[8]=i8y; _iyRef[9]=i9y; _iyRef[10]=i10y; _iyRef[11]=i11y;
            _iyRef[12]=i12y; _iyRef[13]=i13y; _iyRef[14]=i14y; _iyRef[15]=i15y;
            _iyRef[16]=i16y; _iyRef[17]=i17y; _iyRef[18]=i18y; _iyRef[19]=i19y;
            _iyRef[20]=i20y; _iyRef[21]=i21y; _iyRef[22]=i22y; _iyRef[23]=i23y;
            _iyRef[24]=i24y; _iyRef[25]=i25y; _iyRef[26]=i26y; _iyRef[27]=i27y;
            _iyRef[28]=i28y; _iyRef[29]=i29y; _iyRef[30]=i30y; _iyRef[31]=i31y;

            _oxRef[0]=o0x; _oxRef[1]=o1x; _oxRef[2]=o2x; _oxRef[3]=o3x;
            _oxRef[4]=o4x; _oxRef[5]=o5x; _oxRef[6]=o6x; _oxRef[7]=o7x;
            _oxRef[8]=o8x; _oxRef[9]=o9x; _oxRef[10]=o10x; _oxRef[11]=o11x;
            _oxRef[12]=o12x; _oxRef[13]=o13x; _oxRef[14]=o14x; _oxRef[15]=o15x;
            _oxRef[16]=o16x; _oxRef[17]=o17x; _oxRef[18]=o18x; _oxRef[19]=o19x;
            _oxRef[20]=o20x; _oxRef[21]=o21x; _oxRef[22]=o22x; _oxRef[23]=o23x;
            _oxRef[24]=o24x; _oxRef[25]=o25x; _oxRef[26]=o26x; _oxRef[27]=o27x;
            _oxRef[28]=o28x; _oxRef[29]=o29x; _oxRef[30]=o30x; _oxRef[31]=o31x;

            _oyRef[0]=o0y; _oyRef[1]=o1y; _oyRef[2]=o2y; _oyRef[3]=o3y;
            _oyRef[4]=o4y; _oyRef[5]=o5y; _oyRef[6]=o6y; _oyRef[7]=o7y;
            _oyRef[8]=o8y; _oyRef[9]=o9y; _oyRef[10]=o10y; _oyRef[11]=o11y;
            _oyRef[12]=o12y; _oyRef[13]=o13y; _oyRef[14]=o14y; _oyRef[15]=o15y;
            _oyRef[16]=o16y; _oyRef[17]=o17y; _oyRef[18]=o18y; _oyRef[19]=o19y;
            _oyRef[20]=o20y; _oyRef[21]=o21y; _oyRef[22]=o22y; _oyRef[23]=o23y;
            _oyRef[24]=o24y; _oyRef[25]=o25y; _oyRef[26]=o26y; _oyRef[27]=o27y;
            _oyRef[28]=o28y; _oyRef[29]=o29y; _oyRef[30]=o30y; _oyRef[31]=o31y;

            _pzRef[0]=p0z; _pzRef[1]=p1z; _pzRef[2]=p2z; _pzRef[3]=p3z;
            _pzRef[4]=p4z; _pzRef[5]=p5z; _pzRef[6]=p6z; _pzRef[7]=p7z;
            _pzRef[8]=p8z; _pzRef[9]=p9z; _pzRef[10]=p10z; _pzRef[11]=p11z;
            _pzRef[12]=p12z; _pzRef[13]=p13z; _pzRef[14]=p14z; _pzRef[15]=p15z;
            _pzRef[16]=p16z; _pzRef[17]=p17z; _pzRef[18]=p18z; _pzRef[19]=p19z;
            _pzRef[20]=p20z; _pzRef[21]=p21z; _pzRef[22]=p22z; _pzRef[23]=p23z;
            _pzRef[24]=p24z; _pzRef[25]=p25z; _pzRef[26]=p26z; _pzRef[27]=p27z;
            _pzRef[28]=p28z; _pzRef[29]=p29z; _pzRef[30]=p30z; _pzRef[31]=p31z;
        }

        private void WriteFields()
        {
            if (_pxRef == null || _pxRef.Length < MaxPoints || _pzRef == null) return;
            p0x=_pxRef[0]; p1x=_pxRef[1]; p2x=_pxRef[2]; p3x=_pxRef[3];
            p4x=_pxRef[4]; p5x=_pxRef[5]; p6x=_pxRef[6]; p7x=_pxRef[7];
            p8x=_pxRef[8]; p9x=_pxRef[9]; p10x=_pxRef[10]; p11x=_pxRef[11];
            p12x=_pxRef[12]; p13x=_pxRef[13]; p14x=_pxRef[14]; p15x=_pxRef[15];
            p16x=_pxRef[16]; p17x=_pxRef[17]; p18x=_pxRef[18]; p19x=_pxRef[19];
            p20x=_pxRef[20]; p21x=_pxRef[21]; p22x=_pxRef[22]; p23x=_pxRef[23];
            p24x=_pxRef[24]; p25x=_pxRef[25]; p26x=_pxRef[26]; p27x=_pxRef[27];
            p28x=_pxRef[28]; p29x=_pxRef[29]; p30x=_pxRef[30]; p31x=_pxRef[31];

            p0y=_pyRef[0]; p1y=_pyRef[1]; p2y=_pyRef[2]; p3y=_pyRef[3];
            p4y=_pyRef[4]; p5y=_pyRef[5]; p6y=_pyRef[6]; p7y=_pyRef[7];
            p8y=_pyRef[8]; p9y=_pyRef[9]; p10y=_pyRef[10]; p11y=_pyRef[11];
            p12y=_pyRef[12]; p13y=_pyRef[13]; p14y=_pyRef[14]; p15y=_pyRef[15];
            p16y=_pyRef[16]; p17y=_pyRef[17]; p18y=_pyRef[18]; p19y=_pyRef[19];
            p20y=_pyRef[20]; p21y=_pyRef[21]; p22y=_pyRef[22]; p23y=_pyRef[23];
            p24y=_pyRef[24]; p25y=_pyRef[25]; p26y=_pyRef[26]; p27y=_pyRef[27];
            p28y=_pyRef[28]; p29y=_pyRef[29]; p30y=_pyRef[30]; p31y=_pyRef[31];

            i0x=_ixRef[0]; i1x=_ixRef[1]; i2x=_ixRef[2]; i3x=_ixRef[3];
            i4x=_ixRef[4]; i5x=_ixRef[5]; i6x=_ixRef[6]; i7x=_ixRef[7];
            i8x=_ixRef[8]; i9x=_ixRef[9]; i10x=_ixRef[10]; i11x=_ixRef[11];
            i12x=_ixRef[12]; i13x=_ixRef[13]; i14x=_ixRef[14]; i15x=_ixRef[15];
            i16x=_ixRef[16]; i17x=_ixRef[17]; i18x=_ixRef[18]; i19x=_ixRef[19];
            i20x=_ixRef[20]; i21x=_ixRef[21]; i22x=_ixRef[22]; i23x=_ixRef[23];
            i24x=_ixRef[24]; i25x=_ixRef[25]; i26x=_ixRef[26]; i27x=_ixRef[27];
            i28x=_ixRef[28]; i29x=_ixRef[29]; i30x=_ixRef[30]; i31x=_ixRef[31];

            i0y=_iyRef[0]; i1y=_iyRef[1]; i2y=_iyRef[2]; i3y=_iyRef[3];
            i4y=_iyRef[4]; i5y=_iyRef[5]; i6y=_iyRef[6]; i7y=_iyRef[7];
            i8y=_iyRef[8]; i9y=_iyRef[9]; i10y=_iyRef[10]; i11y=_iyRef[11];
            i12y=_iyRef[12]; i13y=_iyRef[13]; i14y=_iyRef[14]; i15y=_iyRef[15];
            i16y=_iyRef[16]; i17y=_iyRef[17]; i18y=_iyRef[18]; i19y=_iyRef[19];
            i20y=_iyRef[20]; i21y=_iyRef[21]; i22y=_iyRef[22]; i23y=_iyRef[23];
            i24y=_iyRef[24]; i25y=_iyRef[25]; i26y=_iyRef[26]; i27y=_iyRef[27];
            i28y=_iyRef[28]; i29y=_iyRef[29]; i30y=_iyRef[30]; i31y=_iyRef[31];

            o0x=_oxRef[0]; o1x=_oxRef[1]; o2x=_oxRef[2]; o3x=_oxRef[3];
            o4x=_oxRef[4]; o5x=_oxRef[5]; o6x=_oxRef[6]; o7x=_oxRef[7];
            o8x=_oxRef[8]; o9x=_oxRef[9]; o10x=_oxRef[10]; o11x=_oxRef[11];
            o12x=_oxRef[12]; o13x=_oxRef[13]; o14x=_oxRef[14]; o15x=_oxRef[15];
            o16x=_oxRef[16]; o17x=_oxRef[17]; o18x=_oxRef[18]; o19x=_oxRef[19];
            o20x=_oxRef[20]; o21x=_oxRef[21]; o22x=_oxRef[22]; o23x=_oxRef[23];
            o24x=_oxRef[24]; o25x=_oxRef[25]; o26x=_oxRef[26]; o27x=_oxRef[27];
            o28x=_oxRef[28]; o29x=_oxRef[29]; o30x=_oxRef[30]; o31x=_oxRef[31];

            o0y=_oyRef[0]; o1y=_oyRef[1]; o2y=_oyRef[2]; o3y=_oyRef[3];
            o4y=_oyRef[4]; o5y=_oyRef[5]; o6y=_oyRef[6]; o7y=_oyRef[7];
            o8y=_oyRef[8]; o9y=_oyRef[9]; o10y=_oyRef[10]; o11y=_oyRef[11];
            o12y=_oyRef[12]; o13y=_oyRef[13]; o14y=_oyRef[14]; o15y=_oyRef[15];
            o16y=_oyRef[16]; o17y=_oyRef[17]; o18y=_oyRef[18]; o19y=_oyRef[19];
            o20y=_oyRef[20]; o21y=_oyRef[21]; o22y=_oyRef[22]; o23y=_oyRef[23];
            o24y=_oyRef[24]; o25y=_oyRef[25]; o26y=_oyRef[26]; o27y=_oyRef[27];
            o28y=_oyRef[28]; o29y=_oyRef[29]; o30y=_oyRef[30]; o31y=_oyRef[31];

            p0z=_pzRef[0]; p1z=_pzRef[1]; p2z=_pzRef[2]; p3z=_pzRef[3];
            p4z=_pzRef[4]; p5z=_pzRef[5]; p6z=_pzRef[6]; p7z=_pzRef[7];
            p8z=_pzRef[8]; p9z=_pzRef[9]; p10z=_pzRef[10]; p11z=_pzRef[11];
            p12z=_pzRef[12]; p13z=_pzRef[13]; p14z=_pzRef[14]; p15z=_pzRef[15];
            p16z=_pzRef[16]; p17z=_pzRef[17]; p18z=_pzRef[18]; p19z=_pzRef[19];
            p20z=_pzRef[20]; p21z=_pzRef[21]; p22z=_pzRef[22]; p23z=_pzRef[23];
            p24z=_pzRef[24]; p25z=_pzRef[25]; p26z=_pzRef[26]; p27z=_pzRef[27];
            p28z=_pzRef[28]; p29z=_pzRef[29]; p30z=_pzRef[30]; p31z=_pzRef[31];
        }

        /// <summary>
        /// Returns the serialized field name for a given point index and component.
        /// Used by editor code to create animation bindings.
        /// </summary>
        public static string GetFieldName(int index, string component)
        {
            return component + index + (component.EndsWith("x") || component.EndsWith("y") ? "" : "");
        }

        public static string PosXField(int i) => "p" + i + "x";
        public static string PosYField(int i) => "p" + i + "y";
        public static string PosZField(int i) => "p" + i + "z";
        public static string InTanXField(int i) => "i" + i + "x";
        public static string InTanYField(int i) => "i" + i + "y";
        public static string OutTanXField(int i) => "o" + i + "x";
        public static string OutTanYField(int i) => "o" + i + "y";
        public const string PointCountField = "pointCount";

        #endregion

        #region Lifecycle

        private void OnEnable()
        {
            if (Application.isPlaying)
                EnsureRuntimeClone();
            else
                EnsurePointsSynced();
        }

        private void Reset()
        {
            EnsurePointsSynced();
        }

        private void EnsurePointsSynced()
        {
            VectorShape shape = GetTargetShape();
            if (shape == null || shape.PointCount == 0) return;
            if (pointCount == shape.PointCount) return;
            CopyFromShape(shape);
        }

        private void OnDisable()
        {
            if (_runtimeShape != null)
            {
                RestoreOriginalShape();
                DestroyImmediate(_runtimeShape);
                _runtimeShape = null;
                _originalShape = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            EnsurePointsSynced();
        }
#endif

        private void OnDidApplyAnimationProperties()
        {
            if (SuppressApply) return;
            ApplyToShape();
        }

        #endregion

        #region Public API

        public ShapePoint GetPoint(int index)
        {
            if (index < 0 || index >= pointCount)
                return new ShapePoint(Vector3.zero);

            ReadFields();
            EnsurePointModes();
            return new ShapePoint(
                new Vector3(_pxRef[index], _pyRef[index], _pzRef[index]),
                new Vector2(_ixRef[index], _iyRef[index]),
                new Vector2(_oxRef[index], _oyRef[index]),
                pointModes[index]);
        }

        public void SetPoint(int index, ShapePoint point)
        {
            if (index < 0 || index >= pointCount) return;
            ReadFields();
            EnsurePointModes();
            _pxRef[index] = point.position.x;
            _pyRef[index] = point.position.y;
            if (_pzRef != null) _pzRef[index] = point.position.z;
            _ixRef[index] = point.inTangent.x;
            _iyRef[index] = point.inTangent.y;
            _oxRef[index] = point.outTangent.x;
            _oyRef[index] = point.outTangent.y;
            pointModes[index] = point.mode;
            WriteFields();
        }

        public void SyncFromShape()
        {
            VectorShape shape = GetTargetShape();
            if (shape == null) return;
            CopyFromShape(shape);
        }

        public void InitializeFromShape()
        {
            VectorShape shape = GetTargetShape();
            if (shape == null || shape.PointCount == 0) return;
            CopyFromShape(shape);
        }

        public void ApplyToShape()
        {
            if (pointCount == 0) return;

            VectorShape shape = GetTargetShape();
            if (shape == null) return;

            ReadFields();
            EnsurePointModes();
            _applyCache.Clear();
            int n = Mathf.Clamp(pointCount, 0, MaxPoints);
            for (int i = 0; i < n; i++)
            {
                _applyCache.Add(new ShapePoint(
                    new Vector3(_pxRef[i], _pyRef[i], _pzRef != null ? _pzRef[i] : 0f),
                    new Vector2(_ixRef[i], _iyRef[i]),
                    new Vector2(_oxRef[i], _oyRef[i]),
                    pointModes[i]));
            }
            shape.SetPoints(_applyCache);
        }

        #endregion

        #region Internal

        [System.NonSerialized] private bool _warnedTruncate;

        // Defensive: guarantees pointModes is a MaxPoints-length array (legacy/short serialized data or a
        // pointCount above its length would otherwise throw IndexOutOfRange during scrub/sync). Preserves entries.
        private void EnsurePointModes()
        {
            if (pointModes != null && pointModes.Length >= MaxPoints) return;
            var tmp = new PointMode[MaxPoints];
            if (pointModes != null) System.Array.Copy(pointModes, tmp, Mathf.Min(pointModes.Length, MaxPoints));
            pointModes = tmp;
        }

        private void CopyFromShape(VectorShape shape)
        {
            EnsurePointModes();
            if (shape.PointCount > MaxPoints && !_warnedTruncate)
            {
                _warnedTruncate = true;
                Debug.LogWarning($"[Dudy] VectorShapeAnimatable on '{name}': shape has {shape.PointCount} points " +
                                 $"but only the first {MaxPoints} can be animated; extra points are ignored.", this);
            }
            int count = Mathf.Min(shape.PointCount, MaxPoints);
            pointCount = count;

            if (_pxRef == null) BuildAccessors();

            for (int i = 0; i < MaxPoints; i++)
            {
                _pxRef[i] = 0; _pyRef[i] = 0; _pzRef[i] = 0;
                _ixRef[i] = 0; _iyRef[i] = 0;
                _oxRef[i] = 0; _oyRef[i] = 0;
                pointModes[i] = PointMode.Corner;
            }

            for (int i = 0; i < count; i++)
            {
                var pt = shape.GetPoint(i);
                _pxRef[i] = pt.position.x;
                _pyRef[i] = pt.position.y;
                _pzRef[i] = pt.position.z;
                _ixRef[i] = pt.inTangent.x;
                _iyRef[i] = pt.inTangent.y;
                _oxRef[i] = pt.outTangent.x;
                _oyRef[i] = pt.outTangent.y;
                pointModes[i] = pt.mode;
            }

            WriteFields();
        }

        private void EnsureRuntimeClone()
        {
            VectorShape source = GetTargetShape();
            if (source == null || _runtimeShape != null) return;

            _originalShape = source;
            _runtimeShape = Instantiate(source);
            _runtimeShape.name = source.name + " (Animated)";
            SetTargetShape(_runtimeShape);
        }

        private void RestoreOriginalShape()
        {
            if (_originalShape == null) return;
            SetTargetShape(_originalShape);
        }

        private VectorShape GetTargetShape()
        {
            var shapeBase = GetComponent<VectorShapeBase>();
            if (shapeBase != null) return shapeBase.Shape;

            var graphic = GetComponent<VectorShapeGraphic>();
            if (graphic != null) return graphic.Shape;

            return null;
        }

        private void SetTargetShape(VectorShape shape)
        {
            var shapeBase = GetComponent<VectorShapeBase>();
            if (shapeBase != null)
            {
                shapeBase.Shape = shape;
                return;
            }

            var graphic = GetComponent<VectorShapeGraphic>();
            if (graphic != null)
                graphic.Shape = shape;
        }

        #endregion
    }
}
