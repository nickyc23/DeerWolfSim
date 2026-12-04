using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

namespace DeerWolfSim
{
    public sealed class HabitatCamera : MonoBehaviour
    {
        public PlaneHabitatGenerator surface;
        private Vector3 focus;
        private float distance = 45;

        private void Start()
        {
            focus = surface.transform.position;
            UpdateView();
        }

        private void LateUpdate()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null) return;
            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            float z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            focus += new Vector3(x, 0, z) * (distance * .6f * Time.deltaTime);
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                distance = Mathf.Clamp(distance * Mathf.Exp(-Input.mouseScrollDelta.y * .12f), 7, 220);
            focus = surface.ClampToSurface(focus, 0);
            UpdateView();
        }

        private void UpdateView()
        {
            transform.position = focus + new Vector3(0, .8f, -.6f) * distance;
            transform.LookAt(focus);
        }
    }
}
