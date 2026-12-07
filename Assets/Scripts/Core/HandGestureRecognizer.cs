using UnityEngine;
using UnityEngine.XR.Hands;

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Joint bend angles (in degrees) for a non-thumb finger: MCP, PIP, and DIP joints.
    /// </summary>
    public readonly struct FingerBendAngles
    {
        public readonly float McpDeg;
        public readonly float PipDeg;
        public readonly float DipDeg;

        public FingerBendAngles(float mcpDeg, float pipDeg, float dipDeg)
        {
            McpDeg = mcpDeg;
            PipDeg = pipDeg;
            DipDeg = dipDeg;
        }
    }

    /// <summary>
    /// Pure C# zero-GC recognizer for bare-hand XR gestures (Index Pinch, Open Palm, Finger Gun).
    /// </summary>
    public sealed class HandGestureRecognizer
    {
        private const float PinchEnterDistanceMeters = 0.032f;
        private const float PinchExitDistanceMeters = 0.048f;
        private const float MiddlePinchEnterDistanceMeters = 0.042f;
        private const float MiddlePinchExitDistanceMeters = 0.058f;
        private const float MiddlePinchIndexGuardMeters = 0.020f;
        private const float ExtendedRatioThreshold = 1.18f;
        private const float ExtendedDotThreshold = 0.45f;
        private const float CurledRatioThreshold = 1.12f;
        private const float CurledDotThreshold = 0.25f;

        /// <summary>
        /// Evaluates index-thumb pinch with hysteresis to prevent rapid chatter near threshold.
        /// </summary>
        public bool IsIndexPinch(XRHand hand, bool currentlyPinching)
        {
            if (!hand.isTracked)
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return false;
            }

            float dist = Vector3.Distance(thumbTip.position, indexTip.position);
            float threshold = currentlyPinching ? PinchExitDistanceMeters : PinchEnterDistanceMeters;
            return dist <= threshold;
        }

        /// <summary>
        /// Evaluates middle-thumb pinch with hysteresis while guarding against simultaneous tight index pinch.
        /// </summary>
        public bool IsMiddlePinch(XRHand hand, bool currentlyPinching)
        {
            if (!hand.isTracked)
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out Pose middleTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return false;
            }

            float middleDist = Vector3.Distance(thumbTip.position, middleTip.position);
            float indexDist = Vector3.Distance(thumbTip.position, indexTip.position);
            if (indexDist <= MiddlePinchIndexGuardMeters && indexDist < middleDist * 0.75f)
            {
                return false;
            }

            float threshold = currentlyPinching ? MiddlePinchExitDistanceMeters : MiddlePinchEnterDistanceMeters;
            return middleDist <= threshold;
        }

        /// <summary>
        /// Returns true when Index and Middle fingers are extended while Ring and Little are curled (Peace / Victory pose).
        /// </summary>
        public bool IsPeaceSign(XRHand hand)
        {
            if (!hand.isTracked || IsIndexPinch(hand, false))
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose) ||
                !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return false;
            }

            if (Vector3.Distance(thumbTip.position, indexTip.position) < 0.040f)
            {
                return false;
            }

            Vector3 wristPos = wristPose.position;
            return IsFingerExtendedByAngles(hand, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, wristPos, 85f, 48f) &&
                   IsFingerExtendedByAngles(hand, XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, wristPos, 85f, 48f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, wristPos, 92f, 48f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip, wristPos, 92f, 48f);
        }

        /// <summary>
        /// Returns true when all four fingers are extended and thumb is separated from the index finger.
        /// </summary>
        public bool IsOpenPalm(XRHand hand)
        {
            if (!hand.isTracked || IsIndexPinch(hand, false))
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose) ||
                !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return false;
            }

            if (Vector3.Distance(thumbTip.position, indexTip.position) < 0.045f)
            {
                return false;
            }

            Vector3 wristPos = wristPose.position;
            return IsFingerExtendedByAngles(hand, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, wristPos, 78f, 46f) &&
                   IsFingerExtendedByAngles(hand, XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, wristPos, 78f, 46f) &&
                   IsFingerExtendedByAngles(hand, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, wristPos, 78f, 46f) &&
                   IsFingerExtendedByAngles(hand, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip, wristPos, 78f, 46f);
        }

        /// <summary>
        /// Returns true when the hand forms a finger-gun pose: index extended, ring + little curled, thumb separated.
        /// Allows middle finger either curled (1-finger gun) or extended (2-finger gun).
        /// </summary>
        public bool IsFingerGun(XRHand hand)
        {
            if (!hand.isTracked || IsIndexPinch(hand, false))
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose) ||
                !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return false;
            }

            if (Vector3.Distance(thumbTip.position, indexTip.position) < 0.040f)
            {
                return false;
            }

            Vector3 wristPos = wristPose.position;
            return IsFingerExtendedByAngles(hand, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, wristPos, 85f, 48f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, wristPos, 92f, 48f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip, wristPos, 92f, 48f);
        }

        /// <summary>
        /// Returns true when all four fingers (index, middle, ring, little) are curled into a closed fist.
        /// </summary>
        public bool IsFist(XRHand hand)
        {
            if (!hand.isTracked)
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose))
            {
                return false;
            }

            Vector3 wristPos = wristPose.position;
            return IsFingerCurledByAngles(hand, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, wristPos, 100f, 52f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, wristPos, 100f, 52f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, wristPos, 100f, 52f) &&
                   IsFingerCurledByAngles(hand, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip, wristPos, 100f, 52f);
        }

        /// <summary>
        /// Returns true when the palm normal points toward the user's head, matching Meta Horizon OS system-gesture orientation.
        /// </summary>
        public bool IsPalmFacingHead(XRHand hand, Transform trackingOriginSpace, Transform headCamera)
        {
            if (headCamera == null || !TryGetPalmPose(hand, out Pose palmPose))
            {
                return false;
            }

            Vector3 palmWorldPos = trackingOriginSpace != null
                ? trackingOriginSpace.TransformPoint(palmPose.position)
                : palmPose.position;
            Quaternion palmWorldRot = trackingOriginSpace != null
                ? trackingOriginSpace.rotation * palmPose.rotation
                : palmPose.rotation;

            Vector3 palmNormal = palmWorldRot * Vector3.down;
            Vector3 toHead = (headCamera.position - palmWorldPos).normalized;
            return Vector3.Dot(palmNormal, toHead) > 0.62f;
        }

        /// <summary>
        /// Reads the hand palm pose, falling back to the wrist pose if palm is unavailable.
        /// </summary>
        public bool TryGetPalmPose(XRHand hand, out Pose palmPose)
        {
            if (!hand.isTracked)
            {
                palmPose = Pose.identity;
                return false;
            }

            if (hand.GetJoint(XRHandJointID.Palm).TryGetPose(out palmPose))
            {
                return true;
            }

            return hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out palmPose);
        }

        /// <summary>
        /// Returns a normalized 0..1 pinch value based on thumb-to-index tip proximity.
        /// </summary>
        public float GetPinchNormalized(XRHand hand)
        {
            if (!hand.isTracked)
            {
                return 0f;
            }

            if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbTip) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                return 0f;
            }

            float dist = Vector3.Distance(thumbTip.position, indexTip.position);
            return Mathf.InverseLerp(0.085f, 0.025f, dist);
        }

        /// <summary>
        /// Returns a normalized 0..1 grip curl value averaged across middle, ring, and little fingers.
        /// </summary>
        public float GetGripCurlNormalized(XRHand hand)
        {
            if (!hand.isTracked || !hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose))
            {
                return 0f;
            }

            Vector3 wristPos = wristPose.position;
            float sum = 0f;
            int validCount = 0;

            AccumulateFingerCurl(hand, XRHandJointID.MiddleTip, XRHandJointID.MiddleProximal, wristPos, ref sum, ref validCount);
            AccumulateFingerCurl(hand, XRHandJointID.RingTip, XRHandJointID.RingProximal, wristPos, ref sum, ref validCount);
            AccumulateFingerCurl(hand, XRHandJointID.LittleTip, XRHandJointID.LittleProximal, wristPos, ref sum, ref validCount);

            return validCount > 0 ? Mathf.Clamp01(sum / validCount) : 0f;
        }

        private static void AccumulateFingerCurl(
            XRHand hand,
            XRHandJointID tipId,
            XRHandJointID proximalId,
            Vector3 wristPos,
            ref float sum,
            ref int validCount)
        {
            if (!hand.GetJoint(tipId).TryGetPose(out Pose tipPose) ||
                !hand.GetJoint(proximalId).TryGetPose(out Pose proxPose))
            {
                return;
            }

            float proxDist = Vector3.Distance(proxPose.position, wristPos);
            if (proxDist <= 0.001f)
            {
                return;
            }

            float ratio = Vector3.Distance(tipPose.position, wristPos) / proxDist;
            sum += Mathf.InverseLerp(2.15f, 1.15f, ratio);
            validCount++;
        }

        /// <summary>
        /// Computes individual MCP, PIP, and DIP flexion angles in degrees for a tracked finger.
        /// </summary>
        public bool TryGetFingerBendAngles(
            XRHand hand,
            XRHandJointID metacarpal,
            XRHandJointID proximal,
            XRHandJointID intermediate,
            XRHandJointID distal,
            XRHandJointID tip,
            out FingerBendAngles angles)
        {
            angles = default;
            if (!hand.isTracked)
            {
                return false;
            }

            if (!hand.GetJoint(proximal).TryGetPose(out Pose proxPose) ||
                !hand.GetJoint(intermediate).TryGetPose(out Pose interPose) ||
                !hand.GetJoint(distal).TryGetPose(out Pose distPose) ||
                !hand.GetJoint(tip).TryGetPose(out Pose tipPose))
            {
                return false;
            }

            Pose metaPose;
            if (!hand.GetJoint(metacarpal).TryGetPose(out metaPose) &&
                !hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out metaPose))
            {
                return false;
            }

            Vector3 dirMeta = (proxPose.position - metaPose.position).normalized;
            Vector3 dirProx = (interPose.position - proxPose.position).normalized;
            Vector3 dirInter = (distPose.position - interPose.position).normalized;
            Vector3 dirDist = (tipPose.position - distPose.position).normalized;

            float mcpDeg = Mathf.Clamp(Vector3.Angle(dirMeta, dirProx), 0f, 95f);
            float pipDeg = Mathf.Clamp(Vector3.Angle(dirProx, dirInter), 0f, 110f);
            float dipDeg = Mathf.Clamp(Vector3.Angle(dirInter, dirDist), 0f, 90f);
            angles = new FingerBendAngles(mcpDeg, pipDeg, dipDeg);
            return true;
        }

        /// <summary>
        /// Computes thumb MCP/IP flexion angles in degrees and normalized thumb-to-finger opposition (0..1).
        /// </summary>
        public bool TryGetThumbBendAngles(
            XRHand hand,
            out float mcpDeg,
            out float ipDeg,
            out float oppositionNormalized)
        {
            mcpDeg = 0f;
            ipDeg = 0f;
            oppositionNormalized = 0f;

            if (!hand.isTracked)
            {
                return false;
            }

            if (!hand.GetJoint(XRHandJointID.ThumbMetacarpal).TryGetPose(out Pose metaPose) ||
                !hand.GetJoint(XRHandJointID.ThumbProximal).TryGetPose(out Pose proxPose) ||
                !hand.GetJoint(XRHandJointID.ThumbDistal).TryGetPose(out Pose distPose) ||
                !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose tipPose))
            {
                return false;
            }

            Vector3 dirMeta = (proxPose.position - metaPose.position).normalized;
            Vector3 dirProx = (distPose.position - proxPose.position).normalized;
            Vector3 dirDist = (tipPose.position - distPose.position).normalized;

            mcpDeg = Mathf.Clamp(Vector3.Angle(dirMeta, dirProx), 0f, 55f);
            ipDeg = Mathf.Clamp(Vector3.Angle(dirProx, dirDist), 0f, 85f);

            float closestDist = 0.2f;
            if (hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexTip))
            {
                closestDist = Mathf.Min(closestDist, Vector3.Distance(tipPose.position, indexTip.position));
            }
            if (hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out Pose middleTip))
            {
                closestDist = Mathf.Min(closestDist, Vector3.Distance(tipPose.position, middleTip.position));
            }
            if (closestDist >= 0.19f && hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose indexProx))
            {
                closestDist = Vector3.Distance(tipPose.position, indexProx.position);
            }

            oppositionNormalized = Mathf.InverseLerp(0.095f, 0.032f, closestDist);
            return true;
        }

        private bool TryGetFingerTotalBend(
            XRHand hand,
            XRHandJointID metacarpal,
            XRHandJointID proximal,
            XRHandJointID intermediate,
            XRHandJointID distal,
            XRHandJointID tip,
            out float totalDeg,
            out float pipDeg)
        {
            if (TryGetFingerBendAngles(hand, metacarpal, proximal, intermediate, distal, tip, out FingerBendAngles angles))
            {
                totalDeg = angles.McpDeg + angles.PipDeg + angles.DipDeg;
                pipDeg = angles.PipDeg;
                return true;
            }

            totalDeg = 0f;
            pipDeg = 0f;
            return false;
        }

        private bool IsFingerExtendedByAngles(
            XRHand hand,
            XRHandJointID metacarpal,
            XRHandJointID proximal,
            XRHandJointID intermediate,
            XRHandJointID distal,
            XRHandJointID tip,
            Vector3 wristPos,
            float maxTotalDeg,
            float maxPipDeg)
        {
            if (TryGetFingerTotalBend(hand, metacarpal, proximal, intermediate, distal, tip, out float totalDeg, out float pipDeg))
            {
                return totalDeg <= maxTotalDeg && pipDeg <= maxPipDeg;
            }

            return IsFingerExtended(hand, tip, proximal, wristPos);
        }

        private bool IsFingerCurledByAngles(
            XRHand hand,
            XRHandJointID metacarpal,
            XRHandJointID proximal,
            XRHandJointID intermediate,
            XRHandJointID distal,
            XRHandJointID tip,
            Vector3 wristPos,
            float minTotalDeg,
            float minPipDeg)
        {
            if (TryGetFingerTotalBend(hand, metacarpal, proximal, intermediate, distal, tip, out float totalDeg, out float pipDeg))
            {
                return totalDeg >= minTotalDeg || pipDeg >= minPipDeg;
            }

            return IsFingerCurled(hand, tip, proximal, wristPos);
        }

        private static bool IsFingerExtended(
            XRHand hand,
            XRHandJointID tipId,
            XRHandJointID proximalId,
            Vector3 wristPos)
        {
            if (!hand.GetJoint(tipId).TryGetPose(out Pose tipPose) ||
                !hand.GetJoint(proximalId).TryGetPose(out Pose proxPose))
            {
                return false;
            }

            float proxDist = Vector3.Distance(proxPose.position, wristPos);
            float tipDist = Vector3.Distance(tipPose.position, wristPos);
            if (proxDist <= 0.001f || tipDist <= proxDist * ExtendedRatioThreshold)
            {
                return false;
            }

            Vector3 wristToProx = (proxPose.position - wristPos).normalized;
            Vector3 proxToTip = (tipPose.position - proxPose.position).normalized;
            return Vector3.Dot(proxToTip, wristToProx) > ExtendedDotThreshold;
        }

        private static bool IsFingerCurled(
            XRHand hand,
            XRHandJointID tipId,
            XRHandJointID proximalId,
            Vector3 wristPos)
        {
            if (!hand.GetJoint(tipId).TryGetPose(out Pose tipPose) ||
                !hand.GetJoint(proximalId).TryGetPose(out Pose proxPose))
            {
                return false;
            }

            float proxDist = Vector3.Distance(proxPose.position, wristPos);
            float tipDist = Vector3.Distance(tipPose.position, wristPos);
            Vector3 wristToProx = (proxPose.position - wristPos).normalized;
            Vector3 proxToTip = (tipPose.position - proxPose.position).normalized;
            float dot = Vector3.Dot(proxToTip, wristToProx);

            bool extended = tipDist > proxDist * ExtendedRatioThreshold && dot > ExtendedDotThreshold;
            return !extended && (tipDist < proxDist * CurledRatioThreshold || dot < CurledDotThreshold);
        }
    }
}
