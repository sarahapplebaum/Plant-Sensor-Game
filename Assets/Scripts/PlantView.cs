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

        [Header("Effects")]
        [Tooltip("Plays when the plant becomes Happy.")]
        [SerializeField] ParticleSystem sparkles;

        [Header("Audio")]
        [Tooltip("Set Spatial Blend to 0 (2D) so sounds play at the same volume wherever the camera is.")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip happyChirpClip;
        [SerializeField] AudioClip sadSighClip;
        [SerializeField] AudioClip deathClip;

        [Header("Animation")]
        [SerializeField] float swayDegrees = 4f;
        [SerializeField] float swaySpeed = 1.5f;
        [Tooltip("How far the plant leans while sleeping.")]
        [SerializeField] float sleepingDroopDegrees = 6f;
        [Tooltip("How far the plant leans while something is wrong.")]
        [SerializeField] float unhappyDroopDegrees = 18f;
        [SerializeField] float bounceHeight = 0.15f;
        [SerializeField] float bounceSeconds = 0.4f;

        bool hasShownAnything;
        Mood shownMood;
        WiltLevel shownWilt;
        float currentAngle;
        float bounce;                                   // extra height from the happy bounce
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

        // Called once each time the mood changes.
        public void PlayMoodChange(Mood mood)
        {
            if (mood == Mood.Happy)
            {
                PlayClip(happyChirpClip);
                if (sparkles != null) sparkles.Play();
                StopAllCoroutines();
                StartCoroutine(Bounce());
            }
            else if (mood != Mood.Sleeping)
            {
                PlayClip(sadSighClip); // one of the "Too ..." moods
            }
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

            // TODO 12: Do the same for the other three leaves models: light wilt, heavy wilt and dead.
            // Hint: wilt == WiltLevel.None is true or false, and that's exactly what SetVisible needs.
        }

        static void SetVisible(GameObject model, bool visible)
        {
            if (model != null) model.SetActive(visible);
        }

        // ---------- Animation ----------

        // Every frame: sway when happy, lean a little when sleeping, droop when something is wrong.
        // The plant leans left and right (around the Z axis), facing a camera that looks along +Z.
        void Update()
        {
            if (plantRoot == null) return;

            float targetAngle = 0f;
            if (shownWilt != WiltLevel.Dead)
            {
                // TODO 13: Pick targetAngle from shownMood.
                //   Happy:     sway back and forth, swayDegrees each way, at swaySpeed.
                //   Sleeping:  lean by sleepingDroopDegrees.
                //   Any other mood: lean by unhappyDroopDegrees.
                // Hint: Mathf.Sin(Time.time * swaySpeed) goes smoothly from -1 to 1 and back, over and over.
                // A negative angle leans the plant the droopy way. Use if / else if / else.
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