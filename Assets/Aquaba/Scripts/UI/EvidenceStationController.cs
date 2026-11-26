using System;
using Aquaba.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Aquaba.UI
{
    public enum EvidenceMediaMode
    {
        PhotoSlideshow = 0,
        VideoClip = 1
    }

    [Serializable]
    public struct EvidencePhotoSlide
    {
        public Texture2D image;
        [TextArea(2, 4)]
        public string caption;
        public string source;
        public string location;
        public string date;
    }

    /// <summary>
    /// Controls the documentary Evidence endpoint (PRD FR-06).
    /// Supports offline local VideoPlayer playback or a 2-3 photo slide carousel,
    /// always displaying verifiable source, location, and date attribution.
    /// </summary>
    public class EvidenceStationController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private AquabaExperienceManager experienceManager;
        [SerializeField] private GameObject stationRoot;

        [Header("Display Elements")]
        [SerializeField] private RawImage mediaDisplay;
        [SerializeField] private Text titleText;
        [SerializeField] private Text captionText;
        [SerializeField] private Text attributionText;
        [SerializeField] private Text slideCounterText;

        [Header("Buttons")]
        [SerializeField] private Button previousSlideButton;
        [SerializeField] private Button nextSlideButton;
        [SerializeField] private Button restartExperienceButton;

        [Header("Media Configuration")]
        [SerializeField] private EvidenceMediaMode mediaMode = EvidenceMediaMode.PhotoSlideshow;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private VideoClip localVideoClip;
        [SerializeField] private string videoTitle = "Real-World Freshwater Degradation Evidence";
        [SerializeField] private string videoCaption = "Placeholder documentary slot — replace with verified local video clip.";
        [SerializeField] private string videoSource = "[PLACEHOLDER SOURCE — Verify before release]";
        [SerializeField] private string videoLocation = "[PLACEHOLDER LOCATION]";
        [SerializeField] private string videoDate = "[YYYY-MM-DD]";

        [Header("Photo Slideshow (2-3 Verified Photos)")]
        [SerializeField] private EvidencePhotoSlide[] photoSlides;
        [SerializeField] private float autoAdvanceSeconds = 8f;

        private int _currentSlideIndex;
        private float _slideTimer;
        private RenderTexture _videoRenderTexture;
        private Texture2D _placeholderTexture;
        private bool _isActive;

        private void Awake()
        {
            if (previousSlideButton != null)
                previousSlideButton.onClick.AddListener(PreviousSlide);
            if (nextSlideButton != null)
                nextSlideButton.onClick.AddListener(NextSlide);
            if (restartExperienceButton != null)
                restartExperienceButton.onClick.AddListener(OnRestartClicked);

            if (photoSlides == null || photoSlides.Length == 0)
            {
                photoSlides = BuildDefaultPlaceholderSlides();
            }
        }

        private void OnDestroy()
        {
            if (_videoRenderTexture != null)
            {
                _videoRenderTexture.Release();
                Destroy(_videoRenderTexture);
            }
            if (_placeholderTexture != null)
            {
                Destroy(_placeholderTexture);
            }
        }

        private void Update()
        {
            if (!_isActive || mediaMode != EvidenceMediaMode.PhotoSlideshow || photoSlides == null || photoSlides.Length <= 1)
            {
                return;
            }

            _slideTimer += Time.deltaTime;
            if (_slideTimer >= autoAdvanceSeconds)
            {
                _slideTimer = 0f;
                NextSlide();
            }
        }

        public void ActivateEvidence()
        {
            _isActive = true;
            _slideTimer = 0f;
            _currentSlideIndex = 0;

            if (stationRoot != null)
            {
                stationRoot.SetActive(true);
            }

            if (mediaMode == EvidenceMediaMode.VideoClip && localVideoClip != null && videoPlayer != null)
            {
                StartLocalVideo();
            }
            else
            {
                ShowSlide(0);
            }
        }

        public void ResetEvidence()
        {
            _isActive = false;
            _slideTimer = 0f;
            _currentSlideIndex = 0;
            if (videoPlayer != null && videoPlayer.isPlaying)
            {
                videoPlayer.Stop();
            }
            ShowSlide(0);
        }

        public void NextSlide()
        {
            if (photoSlides == null || photoSlides.Length == 0) return;
            _slideTimer = 0f;
            _currentSlideIndex = (_currentSlideIndex + 1) % photoSlides.Length;
            ShowSlide(_currentSlideIndex);
        }

        public void PreviousSlide()
        {
            if (photoSlides == null || photoSlides.Length == 0) return;
            _slideTimer = 0f;
            _currentSlideIndex = (_currentSlideIndex - 1 + photoSlides.Length) % photoSlides.Length;
            ShowSlide(_currentSlideIndex);
        }

        private void StartLocalVideo()
        {
            if (_videoRenderTexture == null)
            {
                _videoRenderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
                _videoRenderTexture.Create();
            }

            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = localVideoClip;
            videoPlayer.isLooping = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = _videoRenderTexture;
            videoPlayer.Play();

            if (mediaDisplay != null) mediaDisplay.texture = _videoRenderTexture;
            if (titleText != null) titleText.text = videoTitle;
            if (captionText != null) captionText.text = videoCaption;
            if (attributionText != null)
            {
                attributionText.text = $"Source: {videoSource}  |  Location: {videoLocation}  |  Date: {videoDate}";
            }
            if (slideCounterText != null) slideCounterText.text = "VIDEO";
            SetSlideButtonsVisible(false);
        }

        private void ShowSlide(int index)
        {
            if (photoSlides == null || photoSlides.Length == 0) return;
            index = Mathf.Clamp(index, 0, photoSlides.Length - 1);
            EvidencePhotoSlide slide = photoSlides[index];

            if (mediaDisplay != null)
            {
                mediaDisplay.texture = slide.image != null ? slide.image : GetOrCreatePlaceholderTexture();
            }
            if (titleText != null)
            {
                titleText.text = "REAL-WORLD EVIDENCE  |  CONNECT TO REALITY";
            }
            if (captionText != null)
            {
                captionText.text = slide.caption;
            }
            if (attributionText != null)
            {
                attributionText.text = $"Source: {slide.source}   •   Location: {slide.location}   •   Date: {slide.date}";
            }
            if (slideCounterText != null)
            {
                slideCounterText.text = $"Evidence {index + 1} / {photoSlides.Length}";
            }

            SetSlideButtonsVisible(photoSlides.Length > 1);
        }

        private void SetSlideButtonsVisible(bool visible)
        {
            if (previousSlideButton != null) previousSlideButton.gameObject.SetActive(visible);
            if (nextSlideButton != null) nextSlideButton.gameObject.SetActive(visible);
        }

        private void OnRestartClicked()
        {
            if (experienceManager != null)
            {
                experienceManager.RestartExperience();
            }
        }

        private Texture2D GetOrCreatePlaceholderTexture()
        {
            if (_placeholderTexture != null) return _placeholderTexture;

            _placeholderTexture = new Texture2D(64, 36, TextureFormat.RGBA32, false);
            for (int y = 0; y < 36; y++)
            {
                float t = y / 35f;
                Color c = Color.Lerp(new Color(0.09f, 0.14f, 0.15f), new Color(0.16f, 0.24f, 0.26f), t);
                for (int x = 0; x < 64; x++)
                {
                    _placeholderTexture.SetPixel(x, y, c);
                }
            }
            _placeholderTexture.Apply();
            return _placeholderTexture;
        }

        private static EvidencePhotoSlide[] BuildDefaultPlaceholderSlides()
        {
            return new[]
            {
                new EvidencePhotoSlide
                {
                    caption = "[GREYBOX PLACEHOLDER 1/3] Replace with verified photograph showing plastic & discarded fishing gear accumulation in the target freshwater site.",
                    source = "[Insert Verified Organization / Photographer]",
                    location = "[Insert Freshwater Site & Region]",
                    date = "[YYYY-MM-DD]"
                },
                new EvidencePhotoSlide
                {
                    caption = "[GREYBOX PLACEHOLDER 2/3] Replace with verified photograph documenting turbid water, disturbed riverbed sediment, or aquatic vegetation loss.",
                    source = "[Insert Verified Organization / Photographer]",
                    location = "[Insert Freshwater Site & Region]",
                    date = "[YYYY-MM-DD]"
                },
                new EvidencePhotoSlide
                {
                    caption = "[GREYBOX PLACEHOLDER 3/3] Replace with verified local conservation / biodiversity monitoring evidence for final reflection.",
                    source = "[Insert Verified Organization / Photographer]",
                    location = "[Insert Freshwater Site & Region]",
                    date = "[YYYY-MM-DD]"
                }
            };
        }
    }
}
