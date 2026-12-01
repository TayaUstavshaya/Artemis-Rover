using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ArtemisRover
{
    /// <summary>
    /// GraphicRaycaster для кликов мышью/тачем по World Space Canvas в Editor и десктоп-режиме.
    /// Игнорирует TrackedDeviceEventData, чтобы работать в паре с TrackedDeviceGraphicRaycaster без конфликтов в VR.
    /// </summary>
    public class DesktopGraphicRaycaster : GraphicRaycaster
    {
        protected override void OnEnable()
        {
            base.OnEnable();
            ignoreReversedGraphics = false;
        }

        public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
        {
            if (eventData is TrackedDeviceEventData) return;
            base.Raycast(eventData, resultAppendList);
        }
    }
}
