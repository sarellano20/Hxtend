// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.MixedReality.Toolkit;
using Microsoft.MixedReality.Toolkit.Input;
using UnityEngine;

namespace Microsoft.MixedReality.Toolkit.UI
{
    [AddComponentMenu("Scripts/MRTK/SDK/ToggleHandVisualisation")]
    public class ToggleHandVisualisation : MonoBehaviour
    {
        [Header("Defaults")]
        [Tooltip("Si está activo, al iniciar siempre deja Hand Joint desactivado por defecto.")]
        [SerializeField] private bool disableHandJointsOnStart = true;

        private void Start()
        {
            if (disableHandJointsOnStart)
            {
                // Deja joints OFF por defecto, no toca mesh
                SetHandVisuals(meshEnabled: null, jointsEnabled: false);
            }
        }

        /// <summary>
        /// (OnClick) Oculta todo lo visual de manos (mesh + joints).
        /// </summary>
        public void OnDisableHands()
        {
            SetHandVisuals(meshEnabled: false, jointsEnabled: false);
        }

        /// <summary>
        /// (OnClick) Activa manos (mesh ON) y deja joints OFF siempre.
        /// </summary>
        public void OnEnableHands()
        {
            SetHandVisuals(meshEnabled: true, jointsEnabled: false);
        }

        /// <summary>
        /// (Opcional) Toggle mesh (tu función original).
        /// </summary>
        public void OnToggleHandMesh()
        {
            var inputSystemProfile = CoreServices.InputSystem?.InputSystemProfile;
            if (inputSystemProfile == null) return;

            var handTrackingProfile = inputSystemProfile.HandTrackingProfile;
            if (handTrackingProfile != null)
            {
                handTrackingProfile.EnableHandMeshVisualization =
                    !handTrackingProfile.EnableHandMeshVisualization;

                // IMPORTANTE: siempre mantenemos joints OFF
                handTrackingProfile.EnableHandJointVisualization = false;
            }
        }

        /// <summary>
        /// (Opcional) Toggle joints (si aún lo quieres, pero por defecto lo dejamos OFF).
        /// </summary>
        public void OnToggleHandJoint()
        {
            var inputSystemProfile = CoreServices.InputSystem?.InputSystemProfile;
            if (inputSystemProfile == null) return;

            var handTrackingProfile = inputSystemProfile.HandTrackingProfile;
            if (handTrackingProfile != null)
            {
                handTrackingProfile.EnableHandJointVisualization =
                    !handTrackingProfile.EnableHandJointVisualization;
            }
        }

        // -----------------------
        // Helper
        // -----------------------
        private void SetHandVisuals(bool? meshEnabled, bool? jointsEnabled)
        {
            var inputSystemProfile = CoreServices.InputSystem?.InputSystemProfile;
            if (inputSystemProfile == null) return;

            var handTrackingProfile = inputSystemProfile.HandTrackingProfile;
            if (handTrackingProfile == null) return;

            if (meshEnabled.HasValue)
                handTrackingProfile.EnableHandMeshVisualization = meshEnabled.Value;

            if (jointsEnabled.HasValue)
                handTrackingProfile.EnableHandJointVisualization = jointsEnabled.Value;
        }
    }
}
