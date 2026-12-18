
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RehabMotion
{
    public struct RepetitionResult
    {
        public int Number;
        public float PeakAngle;
        public float Duration;
    }

    public class RepetitionCounter : MonoBehaviour
    {
        public event Action<RepetitionResult> OnRepetition;

        [Header("Fonte de ângulos superiores")]
        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        [Header("Fonte de ângulos inferiores")]
        [SerializeField] private MonoBehaviour lowerLimbAngleSourceBehaviour;

        [Header("Exercício")]
        [SerializeField] private GameStateManager gameState;

        [Header("Valores manuais")]
        [SerializeField] private TrackedJoint manualJoint = TrackedJoint.RightElbow;
        [SerializeField] private float manualRestAngle = 150f;
        [SerializeField] private float manualTargetAngle = 60f;

        [Header("Correção dos ângulos do cotovelo")]
        [SerializeField] private float fallbackRawRest = 150f;
        [SerializeField] private float fallbackRawFlex = 85f;

        [Header("Debug")]
        [SerializeField] private bool logToConsole = true;

        public const float ExtendedElbowAngle = 175f;
        public const float FlexedElbowAngle = 40f;

        public int Count { get; private set; }
        public bool InTarget { get; private set; }
        public bool IsCalibrating => _calibrating;

        public TrackedJoint Joint => _joint;

        // Leitura para o SessionRecorder (gravar o contexto usado na contagem)
        public bool IsCorrectable => _correctable;
        public float RestThreshold => _rest;
        public float TargetThreshold => _target;
        public float EffectiveRawRest => float.IsNaN(_rawRest) ? fallbackRawRest : _rawRest;
        public float EffectiveRawFlex => float.IsNaN(_rawFlex) ? fallbackRawFlex : _rawFlex;
        public float CurrentAngle { get; private set; } = float.NaN;
        public float RawAngle { get; private set; } = float.NaN;

        private IAngleSource _source;
        private ILowerLimbAngleSource _lowerSource;

        private TrackedJoint _joint;
        private float _rest;
        private float _target;
        private bool _targetIsLower;

        // Calibração
        private bool _correctable;
        private bool _calibrating;
        private float _rawRest = float.NaN;
        private float _rawFlex = float.NaN;

        private readonly List<Sample> _samples = new List<Sample>();

        private struct Sample
        {
            public float Time;
            public float Value;
        }

        // Deteção do lado
        private bool _detecting;
        private float _lMin, _lMax, _rMin, _rMax;

        // Repetição em curso
        private bool _leftRest;
        private float _leftRestTime;
        private float _peak;

        public float Progress
        {
            get
            {
                if (float.IsNaN(CurrentAngle))
                    return 0f;

                return Mathf.Clamp01(
                    Mathf.InverseLerp(_rest, _target, CurrentAngle)
                );
            }
        }

        private void OnEnable()
        {
            if (angleSourceBehaviour == null)
                angleSourceBehaviour = FindFirstObjectByType<AngleSmoother>();

            if (lowerLimbAngleSourceBehaviour == null)
                lowerLimbAngleSourceBehaviour =
                    FindFirstObjectByType<LowerLimbAngleSmoother>();

            if (gameState == null)
                gameState = FindFirstObjectByType<GameStateManager>();

            _source = angleSourceBehaviour as IAngleSource;
            _lowerSource =
                lowerLimbAngleSourceBehaviour as ILowerLimbAngleSource;

            if (_source == null && _lowerSource == null)
            {
                Debug.LogError(
                    "RepetitionCounter: nenhuma fonte de ângulos válida foi encontrada.",
                    this
                );
                return;
            }

            LoadExercise();
            ResetCount();

            if (_source != null)
                _source.OnAngles += HandleUpperAngles;

            if (_lowerSource != null)
                _lowerSource.OnAngles += HandleLowerAngles;
        }

        private void OnDisable()
        {
            if (_source != null)
                _source.OnAngles -= HandleUpperAngles;

            if (_lowerSource != null)
                _lowerSource.OnAngles -= HandleLowerAngles;
        }

        // ---------------------------------------------------------
        // CARREGAR EXERCÍCIO
        // ---------------------------------------------------------

        private void LoadExercise()
        {
            var ex = gameState != null
                ? gameState.SelectedExercise
                : null;

            if (ex != null)
            {
                _joint = ex.Joint;

                bool startsHigh = ex.StartAngle > ex.TargetAngle;

                _rest = startsHigh
                    ? ex.HighThreshold
                    : ex.LowThreshold;

                _target = startsHigh
                    ? ex.LowThreshold
                    : ex.HighThreshold;

                _correctable = IsElbow(_joint);
            }
            else
            {
                _joint = manualJoint;
                _rest = manualRestAngle;
                _target = manualTargetAngle;
                _correctable = IsElbow(_joint);
            }

            _targetIsLower = _target < _rest;

            _rawRest = float.NaN;
            _rawFlex = float.NaN;
        }

        public void ResetCount()
        {
            Count = 0;
            InTarget = false;

            CurrentAngle = float.NaN;
            RawAngle = float.NaN;

            _calibrating = false;
            _detecting = false;

            _samples.Clear();
            _leftRest = false;
        }

        public void SetJoint(TrackedJoint joint)
        {
            _joint = joint;
            _correctable = IsElbow(joint);
        }

        // ---------------------------------------------------------
        // DETEÇÃO DO LADO
        // ---------------------------------------------------------

        public void StartSideDetection()
        {
            _detecting = true;

            _lMin = _rMin = float.PositiveInfinity;
            _lMax = _rMax = float.NegativeInfinity;
        }

        public bool FinishSideDetection()
        {
            _detecting = false;
            _samples.Clear();

            float lr = _lMax >= _lMin ? _lMax - _lMin : 0f;
            float rr = _rMax >= _rMin ? _rMax - _rMin : 0f;

            if (Mathf.Max(lr, rr) < 20f || Mathf.Abs(lr - rr) < 10f)
            {
                if (logToConsole)
                    Debug.Log(
                        $"Lado: nao foi possivel decidir (amplitude esq {lr:F0} / dir {rr:F0}); a usar {_joint}"
                    );

                return false;
            }

            bool right = rr > lr;
            bool elbow = IsElbow(_joint);

            SetJoint(elbow
                ? (right ? TrackedJoint.RightElbow : TrackedJoint.LeftElbow)
                : (right ? TrackedJoint.RightShoulder : TrackedJoint.LeftShoulder));

            if (logToConsole)
                Debug.Log(
                    $"Lado detetado: {_joint} (amplitude esq {lr:F0} / dir {rr:F0})"
                );

            return true;
        }

        private void TrackSides(UpperLimbAngles a)
        {
            bool elbow = IsElbow(_joint);

            float l = elbow ? a.LeftElbow : a.LeftShoulder;
            float r = elbow ? a.RightElbow : a.RightShoulder;

            if (!float.IsNaN(l))
            {
                _lMin = Mathf.Min(_lMin, l);
                _lMax = Mathf.Max(_lMax, l);
            }

            if (!float.IsNaN(r))
            {
                _rMin = Mathf.Min(_rMin, r);
                _rMax = Mathf.Max(_rMax, r);
            }
        }

        // ---------------------------------------------------------
        // CALIBRAÇÃO
        // ---------------------------------------------------------

        public void StartCalibration()
        {
            _samples.Clear();
            _calibrating = true;

            InTarget = false;
            _leftRest = false;
        }

        public void FinishCalibration()
        {
            _calibrating = false;
            _samples.Clear();
        }

        public float MeasureRaw(float windowSeconds)
        {
            float now = Time.time;
            var values = new List<float>();

            foreach (Sample s in _samples)
            {
                if (now - s.Time <= windowSeconds)
                    values.Add(s.Value);
            }

            if (values.Count < 5)
                return float.NaN;

            values.Sort();

            return values[values.Count / 2];
        }

        public bool SetCalibration(float rawRest, float rawFlex)
        {
            bool valid =
                !float.IsNaN(rawRest) &&
                !float.IsNaN(rawFlex) &&
                rawRest - rawFlex >= 25f;

            _rawRest = valid ? rawRest : float.NaN;
            _rawFlex = valid ? rawFlex : float.NaN;

            if (logToConsole)
            {
                Debug.Log(valid
                    ? $"Calibração: esticado medido {rawRest:F0}° -> {ExtendedElbowAngle:F0}° | dobrado medido {rawFlex:F0}° -> {FlexedElbowAngle:F0}°"
                    : $"Calibração inválida: a usar valores por omissão {fallbackRawRest:F0}° e {fallbackRawFlex:F0}°");
            }

            return valid;
        }

        // Calibração só com o braço esticado (pose em T do SessionStartFlow).
        // O valor "dobrado" não é medido: estima-se deslocando o valor por omissão pela mesma
        // diferença, o que mantém a escala da correção e acerta o ponto de partida.
        public bool SetRestOnlyCalibration(float rawRest)
        {
            if (float.IsNaN(rawRest) || rawRest < 110f || rawRest > 185f)
                return SetCalibration(float.NaN, float.NaN);

            float rawFlex = fallbackRawFlex + (rawRest - fallbackRawRest);
            return SetCalibration(rawRest, rawFlex);
        }

        private float Correct(float raw)
        {
            if (!_correctable)
                return raw;

            float rest = float.IsNaN(_rawRest)
                ? fallbackRawRest
                : _rawRest;

            float flex = float.IsNaN(_rawFlex)
                ? fallbackRawFlex
                : _rawFlex;

            if (rest - flex < 10f)
                return raw;

            float t = (rest - raw) / (rest - flex);

            return Mathf.Clamp(
                ExtendedElbowAngle -
                t * (ExtendedElbowAngle - FlexedElbowAngle),
                0f,
                180f
            );
        }

        // ---------------------------------------------------------
        // RECEBER ÂNGULOS DOS BRAÇOS
        // ---------------------------------------------------------

        private void HandleUpperAngles(UpperLimbAngles angles)
        {
            if (!IsUpperJoint(_joint))
                return;

            if (_detecting)
                TrackSides(angles);

            float raw = SelectUpperAngle(angles);

            ProcessAngle(raw);
        }

        // ---------------------------------------------------------
        // RECEBER ÂNGULOS DAS PERNAS
        // ---------------------------------------------------------

        private void HandleLowerAngles(LowerLimbAngles angles)
        {
            if (IsUpperJoint(_joint))
                return;

            float raw = SelectLowerAngle(angles);

            ProcessAngle(raw);
        }

        // ---------------------------------------------------------
        // SELEÇÃO DOS ÂNGULOS
        // ---------------------------------------------------------

        private float SelectUpperAngle(UpperLimbAngles a)
        {
            switch (_joint)
            {
                case TrackedJoint.LeftElbow:
                    return a.LeftElbow;

                case TrackedJoint.RightElbow:
                    return a.RightElbow;

                case TrackedJoint.LeftShoulder:
                    return a.LeftShoulder;

                case TrackedJoint.RightShoulder:
                    return a.RightShoulder;

                default:
                    return float.NaN;
            }
        }

        private float SelectLowerAngle(LowerLimbAngles a)
        {
            switch (_joint)
            {
                case TrackedJoint.LeftKnee:
                    return a.LeftKnee;

                case TrackedJoint.RightKnee:
                    return a.RightKnee;

                case TrackedJoint.LeftHip:
                    return a.LeftHip;

                case TrackedJoint.RightHip:
                    return a.RightHip;

                default:
                    return float.NaN;
            }
        }

        private static bool IsUpperJoint(TrackedJoint joint)
        {
            return joint == TrackedJoint.LeftElbow ||
                   joint == TrackedJoint.RightElbow ||
                   joint == TrackedJoint.LeftShoulder ||
                   joint == TrackedJoint.RightShoulder;
        }

        private static bool IsElbow(TrackedJoint joint)
        {
            return joint == TrackedJoint.LeftElbow ||
                   joint == TrackedJoint.RightElbow;
        }

        // ---------------------------------------------------------
        // PROCESSAMENTO E CONTAGEM DE REPETIÇÕES
        // ---------------------------------------------------------

        private void ProcessAngle(float raw)
        {
            if (float.IsNaN(raw))
                return;

            RawAngle = raw;

            _samples.Add(new Sample
            {
                Time = Time.time,
                Value = raw
            });

            // Guardar apenas os últimos 4 segundos
            while (_samples.Count > 0 &&
                   Time.time - _samples[0].Time > 4f)
            {
                _samples.RemoveAt(0);
            }

            float angle = Correct(raw);

            CurrentAngle = angle;

            if (_calibrating)
                return;

            if (!InTarget)
            {
                if (!_leftRest)
                {
                    bool left = _targetIsLower
                        ? angle < _rest
                        : angle > _rest;

                    if (left)
                    {
                        _leftRest = true;
                        _leftRestTime = Time.time;
                    }
                }

                bool reached = _targetIsLower
                    ? angle <= _target
                    : angle >= _target;

                if (reached)
                {
                    InTarget = true;
                    _peak = angle;

                    if (!_leftRest)
                        _leftRestTime = Time.time;
                }
            }
            else
            {
                _peak = _targetIsLower
                    ? Mathf.Min(_peak, angle)
                    : Mathf.Max(_peak, angle);

                bool backToRest = _targetIsLower
                    ? angle >= _rest
                    : angle <= _rest;

                if (backToRest)
                {
                    InTarget = false;
                    _leftRest = false;

                    Count++;

                    RepetitionResult result = new RepetitionResult
                    {
                        Number = Count,
                        PeakAngle = _peak,
                        Duration = Time.time - _leftRestTime
                    };

                    if (logToConsole)
                    {
                        Debug.Log(
                            $"Repetição {result.Number} | pico {result.PeakAngle:F0}° | {result.Duration:F1}s"
                        );
                    }

                    OnRepetition?.Invoke(result);
                }
            }

            // Voltou ao repouso sem atingir o alvo
            if (!InTarget && _leftRest)
            {
                bool backToRest = _targetIsLower
                    ? angle >= _rest
                    : angle <= _rest;

                if (backToRest)
                    _leftRest = false;
            }
        }
    }
}
