using UnityEngine;

namespace Codomaster
{
    [AddComponentMenu("")]
    internal sealed class ClockDriver : MonoBehaviour
    {
        private void Update() => Uniclock.Update();

        private void OnApplicationPause(bool paused) => Uniclock.Pause(paused);

        private void OnDestroy() => Uniclock.Shutdown();
    }
}
