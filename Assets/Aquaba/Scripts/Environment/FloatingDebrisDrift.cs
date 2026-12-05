using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Applies gentle underwater current bobbing, lateral sway, and slow tumbling rotation
    /// to suspended plastic debris (bottles and cups) without blocking swimmer movement.
    /// </summary>
    public class FloatingDebrisDrift : MonoBehaviour
    {
        [SerializeField] private float bobAmplitude = 0.08f;
        [SerializeField] private float bobFrequency = 0.55f;
        [SerializeField] private float swayAmplitude = 0.06f;
        [SerializeField] private float swayFrequency = 0.35f;
        [SerializeField] private Vector3 tumbleDegreesPerSecond = new Vector3(4f, 8f, 3f);
        [SerializeField] private float minHeightY = 0.75f;
        [SerializeField] private float maxHeightY = 2.30f;

        private Vector3 _anchorPos;
        private float _phase;

        public void Configure(float minY, float maxY, float bobAmp, float bobFreq, float swayAmp, Vector3 tumbleRate, float phase)
        {
            minHeightY = minY;
            maxHeightY = maxY;
            bobAmplitude = bobAmp;
            bobFrequency = bobFreq;
            swayAmplitude = swayAmp;
            tumbleDegreesPerSecond = tumbleRate;
            _phase = phase;
            _anchorPos = transform.position;
        }

        private void Awake()
        {
            _anchorPos = transform.position;
            if (Mathf.Approximately(_phase, 0f))
            {
                _phase = Random.Range(0f, Mathf.PI * 2f);
            }
        }

        private void Update()
        {
            float t = Time.time;
            float dy = Mathf.Sin((t * bobFrequency) + _phase) * bobAmplitude;
            float dx = Mathf.Cos((t * swayFrequency) + (_phase * 1.37f)) * swayAmplitude;
            float dz = Mathf.Sin((t * swayFrequency * 0.85f) + (_phase * 0.71f)) * (swayAmplitude * 0.8f);

            Vector3 pos = _anchorPos + new Vector3(dx, dy, dz);
            pos.y = Mathf.Clamp(pos.y, minHeightY, maxHeightY);
            transform.position = pos;

            transform.Rotate(tumbleDegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
