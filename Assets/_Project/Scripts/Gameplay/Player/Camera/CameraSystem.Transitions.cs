using CultivationGame.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public partial class CameraSystem
    {
        private IEnumerator TransitionCoroutine(bool toSpiritSense)
        {
            _isTransitioning = true;

            if (toSpiritSense)
                yield return TransitionToSpiritSense();
            else
                yield return TransitionToAction();

            _inSpiritSense = toSpiritSense;
            _isTransitioning = false;
            ApplyLookEnabled();

            // Catch up with a toggle that happened while we were animating.
            if (_desiredSpiritSense != _inSpiritSense)
                StartCoroutine(TransitionCoroutine(_desiredSpiritSense));
        }

        private IEnumerator TransitionToSpiritSense()
        {
            _savedActionWasFirstPerson = _firstPersonView != null && _firstPersonView.Active;
            _firstPersonView?.RememberLook(_mainCamera.transform.rotation);
            _firstPersonView?.Deactivate();
            Vector3 startPos = _mainCamera.transform.position;
            Quaternion startRot = _mainCamera.transform.rotation;
            float currentYaw = _mainCamera.transform.eulerAngles.y;

            // Save Cinemachine state BEFORE disabling — used for smooth return
            _savedActionPos = _mainCamera.transform.position;
            _savedActionRot = _mainCamera.transform.rotation;
            _hasSavedActionState = true;

            // Disable Cinemachine so we can manually drive the main camera
            cinemachineBrain.enabled = false;

            ApplyLookEnabled();

            // Set realm-based zoom range
            if (playerStats != null && playerStats.currentRealm != null)
                spiritSenseCamera.SetMaxZoom(playerStats.currentRealm.spiritSenseRange);

            // Initialize spirit sense — it will drive _mainCamera.transform from now on
            spiritSenseCamera.Initialize(_mainCamera.transform, playerTransform.position, currentYaw);
            var (endPos, endRot) = spiritSenseCamera.GetCurrentState();

            // Animate the main camera from action pose to spirit sense pose
            yield return AnimateCamera(_mainCamera.transform, startPos, startRot, endPos, endRot);

            // Spirit sense takes over driving the main camera
            spiritSenseCamera.SetEnabled(true);

            // Spirit Sense frees the cursor: placement and dismantling aim where the
            // mouse points, orbit is middle mouse, pan is WASD.
            GameStateMachine.SetFreeCursorMode(true);
        }

        private IEnumerator TransitionToAction()
        {
            var (startPos, startRot) = spiritSenseCamera.GetCurrentState();

            // Spirit sense stops driving the camera
            spiritSenseCamera.SetEnabled(false);

            // Use saved Cinemachine position for smooth return (no jump)
            Vector3 endPos;
            Quaternion endRot;
            if (_firstPersonSelected && _firstPersonView != null)
            {
                endPos = _firstPersonView.EyePosition;
                endRot = _firstPersonView.Rotation;
            }
            else if (_hasSavedActionState)
            {
                endPos = _savedActionWasFirstPerson
                    ? playerTransform.position + Vector3.up * 2f - _savedActionRot * Vector3.forward * 4.5f
                    : _savedActionPos;
                endRot = _savedActionRot;
            }
            else
            {
                endPos = ComputeActionCameraPosition();
                endRot = Quaternion.LookRotation(
                    playerTransform.position + Vector3.up * 1.5f - endPos);
            }

            // Animate back toward action position
            yield return AnimateCamera(_mainCamera.transform, startPos, startRot, endPos, endRot);

            // Set camera transform to end position before re-enabling Cinemachine
            // so Cinemachine blends from the correct position
            _mainCamera.transform.position = endPos;
            _mainCamera.transform.rotation = endRot;

            // Re-enable Cinemachine — it picks up from the current transform
            ApplyActionPerspective(false);


            // Restore locked cursor and normal camera controls
            ApplyLookEnabled();
            GameStateMachine.SetFreeCursorMode(false);
        }

        private IEnumerator AnimateCamera(Transform cam, Vector3 startPos, Quaternion startRot,
            Vector3 endPos, Quaternion endRot)
        {
            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = transitionCurve.Evaluate(Mathf.Clamp01(elapsed / transitionDuration));
                cam.position = Vector3.Lerp(startPos, endPos, t);
                cam.rotation = Quaternion.Slerp(startRot, endRot, t);
                yield return null;
            }
            cam.position = endPos;
            cam.rotation = endRot;
        }

        private Vector3 ComputeActionCameraPosition()
        {
            Vector3 playerPos = playerTransform.position;
            Vector3 back = -playerTransform.forward;
            return playerPos + back * 5f + Vector3.up * 2f;
        }
    }
}
