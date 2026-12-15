using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Management;

namespace PolarRun
{
    public sealed class SeatedXr : MonoBehaviour
    {
        private XRManagerSettings manager;
        private bool ownsLoader;

        private IEnumerator Start()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor)
                yield break;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--flat") >= 0)
                yield break;

            XRGeneralSettings settings = XRGeneralSettings.Instance;
            manager = settings == null ? null : settings.Manager;
            if (manager == null || manager.activeLoader != null)
                yield break;
            yield return manager.InitializeLoader();
            if (manager.activeLoader == null)
                yield break;
            manager.StartSubsystems();
            ownsLoader = true;
        }

        private void OnDestroy()
        {
            if (!ownsLoader)
                return;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }
}
