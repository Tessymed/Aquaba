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
        public VideoClip videoClip;
        [TextArea(2, 5)]
        public string caption;
        public string source;
        public string location;
        public string date;
        public string link;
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

        [Header("Proximity Reveal & Turn-Away Hide")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float fadeInDuration = 0.65f;
        [SerializeField] private bool autoRevealByProximity = true;
        [SerializeField] private float revealDistance = 6.0f;
        [SerializeField] private float hideDistance = 7.4f;
        [SerializeField] private float lookAwayDotThreshold = -0.12f;
        [SerializeField] private float hideLookAwayDelay = 0.28f;

        private int _currentSlideIndex;
        private float _slideTimer;
        private float _fadeProgress;
        private float _lookAwayTimer;
        private Transform _viewerTransform;
        private RenderTexture _videoRenderTexture;
        private Texture2D _placeholderTexture;
        private bool _isActive;

        public bool IsCardVisible => _isActive && stationRoot != null && stationRoot.activeInHierarchy;
        public Vector3 CardWorldCenter => stationRoot != null ? stationRoot.transform.position : transform.position;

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

            if (canvasGroup == null && stationRoot != null)
            {
                canvasGroup = stationRoot.GetComponent<CanvasGroup>();
            }
            if (stationRoot != null)
            {
                stationRoot.SetActive(false);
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
            if (_viewerTransform == null && Camera.main != null)
            {
                _viewerTransform = Camera.main.transform;
            }

            if (!_isActive)
            {
                if (autoRevealByProximity && _viewerTransform != null &&
                    IsViewerFacingAndNear(_viewerTransform, revealDistance, 0.08f))
                {
                    if (experienceManager != null)
                    {
                        experienceManager.NotifyZoneEntered(ExperienceStage.Evidence);
                    }
                    ActivateEvidence();
                }
                return;
            }

            // Turn off the card if the user turns away to swim back or leaves proximity
            if (_viewerTransform != null)
            {
                Vector3 toCard = CardWorldCenter - _viewerTransform.position;
                Vector3 toCardXZ = new Vector3(toCard.x, 0f, toCard.z);
                Vector3 fwdXZ = new Vector3(_viewerTransform.forward.x, 0f, _viewerTransform.forward.z);

                bool outOfRange = toCard.magnitude > hideDistance;
                bool turnedAway = toCardXZ.sqrMagnitude > 0.04f && fwdXZ.sqrMagnitude > 0.01f &&
                    Vector3.Dot(fwdXZ.normalized, toCardXZ.normalized) < lookAwayDotThreshold;

                if (outOfRange || turnedAway)
                {
                    _lookAwayTimer += Time.deltaTime;
                    if (_lookAwayTimer >= hideLookAwayDelay)
                    {
                        HideEvidenceCard();
                        return;
                    }
                }
                else
                {
                    _lookAwayTimer = 0f;
                }
            }

            if (canvasGroup != null && _fadeProgress < 1f)
            {
                _fadeProgress = Mathf.MoveTowards(_fadeProgress, 1f, Time.deltaTime / Mathf.Max(0.05f, fadeInDuration));
                canvasGroup.alpha = _fadeProgress;
            }

            if (mediaMode != EvidenceMediaMode.PhotoSlideshow || photoSlides == null || photoSlides.Length <= 1)
            {
                return;
            }

            // Do not auto-advance away while a video slide is actively playing
            if (photoSlides[_currentSlideIndex].videoClip != null)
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

        private bool IsViewerFacingAndNear(Transform viewer, float maxDist, float minFacingDot)
        {
            Vector3 toCard = CardWorldCenter - viewer.position;
            if (toCard.sqrMagnitude > maxDist * maxDist) return false;
            Vector3 toCardXZ = new Vector3(toCard.x, 0f, toCard.z);
            Vector3 fwdXZ = new Vector3(viewer.forward.x, 0f, viewer.forward.z);
            if (toCardXZ.sqrMagnitude < 0.01f || fwdXZ.sqrMagnitude < 0.01f) return true;
            return Vector3.Dot(fwdXZ.normalized, toCardXZ.normalized) >= minFacingDot;
        }

        private void HideEvidenceCard()
        {
            _isActive = false;
            _lookAwayTimer = 0f;
            _fadeProgress = 0f;
            if (videoPlayer != null && videoPlayer.isPlaying)
            {
                videoPlayer.Stop();
            }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
            if (stationRoot != null)
            {
                stationRoot.SetActive(false);
            }
        }

        public void ActivateEvidence()
        {
            if (_isActive && stationRoot != null && stationRoot.activeSelf) return;

            _isActive = true;
            _slideTimer = 0f;
            _lookAwayTimer = 0f;

            if (stationRoot != null)
            {
                stationRoot.SetActive(true);
                if (canvasGroup == null)
                {
                    canvasGroup = stationRoot.GetComponent<CanvasGroup>() ?? stationRoot.AddComponent<CanvasGroup>();
                }
            }
            if (canvasGroup != null)
            {
                _fadeProgress = 0f;
                canvasGroup.alpha = 0f;
            }

            if (mediaMode == EvidenceMediaMode.VideoClip && localVideoClip != null && videoPlayer != null)
            {
                StartLocalVideo();
            }
            else
            {
                ShowSlide(_currentSlideIndex);
            }
        }

        public void ResetEvidence()
        {
            _currentSlideIndex = 0;
            _slideTimer = 0f;
            HideEvidenceCard();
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

            if (slide.videoClip != null && videoPlayer != null)
            {
                if (_videoRenderTexture == null)
                {
                    _videoRenderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
                    _videoRenderTexture.Create();
                }

                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = slide.videoClip;
                videoPlayer.isLooping = true;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.targetTexture = _videoRenderTexture;
                videoPlayer.Play();

                if (mediaDisplay != null) mediaDisplay.texture = _videoRenderTexture;
            }
            else
            {
                if (videoPlayer != null && videoPlayer.isPlaying)
                {
                    videoPlayer.Stop();
                }
                if (mediaDisplay != null)
                {
                    mediaDisplay.texture = slide.image != null ? slide.image : GetOrCreatePlaceholderTexture();
                }
            }

            if (titleText != null)
            {
                titleText.text = slide.videoClip != null
                    ? "REAL-WORLD EVIDENCE  |  UNDERWATER VIDEO"
                    : "REAL-WORLD EVIDENCE  |  CONNECT TO REALITY";
            }
            if (captionText != null)
            {
                captionText.text = slide.caption;
            }
            if (attributionText != null)
            {
                string parts = $"Credit: {slide.source}   |   Date: {slide.date}";
                if (!string.IsNullOrEmpty(slide.link))
                {
                    parts += $"\nLink: {slide.link}";
                }
                else if (!string.IsNullOrEmpty(slide.location))
                {
                    parts += $"   |   Location: {slide.location}";
                }
                attributionText.text = parts;
            }
            if (slideCounterText != null)
            {
                string kind = slide.videoClip != null ? "Video" : "Photo";
                slideCounterText.text = $"Evidence {index + 1} / {photoSlides.Length} ({kind})";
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
