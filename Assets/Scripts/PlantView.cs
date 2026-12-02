using System.Collections;
using UnityEngine;

namespace Sprout
{
    // Draws the 3D plant. The leaves show its health: there is one leaves model
    // per wilt level, and this script turns on the right one and turns off the rest.
    // It also plays simple animations, particles and sounds.
    // It only shows what it's told. It never changes the game state.
    //
    // Suggested hierarchy:
    //   Plant (PlantView)
    //   └─ PlantRoot           <- sways, droops and bounces
    //      └─ LeavesHealthy, LeavesLightWilt, LeavesHeavyWilt, LeavesDead
    //
    // Any model field left empty is skipped, so you can start with a few placeholder cubes.
    public class PlantView : MonoBehaviour
    {
        [Header("Animated parent")]
        [Tooltip("Parent of the leaves models. Put its pivot at the base of the stem so it leans from the soil.")]
        [SerializeField] Transform plantRoot;

        [Header("Leaves models (one per wilt level)")]
        [SerializeField] GameObject leavesHealthy;
        [SerializeField] GameObject leavesLightWilt;
        [SerializeField] GameObject leavesHeavyWilt;
        [SerializeField] GameObject leavesDead;

        [Header("Drink effects")]
        [SerializeField] ParticleSystem droplets;
        [SerializeField] ParticleSystem sparkles;

        [Header("Audio")]
        [Tooltip("Set Spatial Blend to 0 (2D) so sounds play at the same volume wherever the camera is.")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip drinkClip;
        [SerializeField] AudioClip happyChirpClip;
        [SerializeField] AudioClip sadSighClip;
        [SerializeField] AudioClip deathClip;

        [Header("Animation")]
        [SerializeField] float swayDegrees = 4f;
        [SerializeField] float swaySpeed = 1.5f;
        [SerializeField] float thirstyDroopDegrees = 8f;
        [SerializeField] float parchedDroopDegrees = 18f;
        [SerializeField] float bounceHeight = 0.15f;
        [SerializeField] float bounceSeconds = 0.4f;

        bool hasShownAnything;
        Mood shownMood;
        WiltLevel shownWilt;
        float currentAngle;
        float bounce;                                   // extra height from the drink bounce
        Vector3 startScale = Vector3.one;
        Quaternion startRotation = Quaternion.identity; // 3D models often import already rotated

        void Awake()
        {
            if (plantRoot != null)
            {
                startScale = plantRoot.localScale;
                startRotation = plantRoot.localRotation;
            }
        }

        // Show a mood and wilt level. Safe to call every frame: models only change when the wilt level changes.
        // The mood is only used for the sway and droop animation.
        public void Show(Mood mood, WiltLevel wilt)
        {
            shownMood = mood;

            bool wiltChanged = !hasShownAnything || wilt != shownWilt;
            if (!wiltChanged) return;

            hasShownAnything = true;
            shownWilt = wilt;
            ShowLeaves(wilt);
        }

        public void PlayDrink()
        {
            if (droplets != null) droplets.Play();
            if (sparkles != null) sparkles.Play();
            PlayClip(drinkClip);
            StopAllCoroutines();
            StartCoroutine(Bounce());
        }

        public void PlayMoodSound(Mood mood)
        {
            if (mood == Mood.Happy) PlayClip(happyChirpClip);
            else if (mood != Mood.Content) PlayClip(sadSighClip); // Thirsty, Parched or Soggy
        }

        public void PlayDeath()
        {
            PlayClip(deathClip);
        }

        // ---------- Which leaves are visible ----------

        // Each line turns one model on or off, so exactly one set of leaves is visible.
        void ShowLeaves(WiltLevel wilt)
        {
            SetVisible(leavesHealthy, wilt == WiltLevel.None);
            SetVisible(leavesLightWilt, wilt == WiltLevel.Light);
            SetVisible(leavesHeavyWilt, wilt == WiltLevel.Heavy);
            SetVisible(leavesDead, wilt == WiltLevel.Dead);
        }

        static void SetVisible(GameObject model, bool visible)
        {
            if (model != null) model.SetActive(visible);
        }

        // ---------- Animation ----------

        // Every frame: sway when happy, droop when thirsty or parched.
        // The plant leans left and right (around the Z axis), facing a camera that looks along +Z.
        void Update()
        {
            if (plantRoot == null) return;

            float targetAngle = 0f;
            if (shownWilt != WiltLevel.Dead)
            {
                if (shownMood == Mood.Happy) targetAngle = Mathf.Sin(Time.time * swaySpeed) * swayDegrees;
                if (shownMood == Mood.Thirsty) targetAngle = -thirstyDroopDegrees;
                if (shownMood == Mood.Parched) targetAngle = -parchedDroopDegrees;
            }

            // Move part of the way toward the target each frame, for a smooth ease.
            currentAngle = Mathf.Lerp(currentAngle, targetAngle, 5f * Time.deltaTime);

            // Lean in the screen's plane, keeping whatever rotation the model started with.
            plantRoot.localRotation = Quaternion.Euler(0f, 0f, currentAngle) * startRotation;
            plantRoot.localScale = new Vector3(startScale.x, startScale.y * (1f + bounce), startScale.z);
        }

        // A quick stretch up and back down, over bounceSeconds.
        IEnumerator Bounce()
        {
            float elapsed = 0f;
            while (elapsed < bounceSeconds)
            {
                float progress = elapsed / bounceSeconds;               // 0 -> 1
                bounce = Mathf.Sin(progress * Mathf.PI) * bounceHeight; // 0 -> up -> 0
                elapsed += Time.deltaTime;
                yield return null; // wait one frame
            }
            bounce = 0f;
        }

        void PlayClip(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        }
    }
}