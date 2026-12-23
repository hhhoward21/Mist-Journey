using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class AdventurePlayer
{
    const string WaterPath = Assets + "Water/";
    readonly AudioClip[] wading = new AudioClip[6];
    AudioClip heavySplash;
    int previousSplash = -1;

    void StartWaterAudio()
    {
        for (int i = 0; i < wading.Length; ++i)
            wading[i] = Resources.Load<AudioClip>(WaterPath + "Wade" + (i + 1));
        heavySplash = Resources.Load<AudioClip>(WaterPath + "Dive");
        using var input = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(WaterPath + "Waterways").bytes));
        foreach (string name in new[] { "Stream", "Falls" })
        {
            var points = new Vector3[input.ReadInt32()];
            for (int i = 0; i < points.Length; ++i)
                points[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            var source = new GameObject("Water · " + name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = Resources.Load<AudioClip>(WaterPath + name);
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            source.spatialBlend = 1;
            source.spread = name == "Stream" ? 88 : 52;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = name == "Stream" ? 3 : 6;
            source.maxDistance = name == "Stream" ? 26 : 58;
            StartCoroutine(FollowWater(source, points, name == "Stream" ? .43f : .51f));
        }
    }

    // One voice per water type. Preserve elevation where a channel crosses another one.
    IEnumerator FollowWater(AudioSource source, Vector3[] points, float volume)
    {
        float scan = -1;
        Vector3 target = Vector3.zero, position = Vector3.zero;
        bool audible = false;
        while (village && village.Running)
        {
            if (Time.unscaledTime >= scan)
            {
                scan = Time.unscaledTime + .14f;
                Vector3 ear = sceneCamera.transform.position;
                float nearest = source.maxDistance * source.maxDistance;
                audible = false;
                foreach (Vector3 p in points)
                {
                    float distance = (ear - p).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    target = p;
                    audible = true;
                }
                if (audible && !source.isPlaying)
                {
                    position = target;
                    source.transform.position = target;
                    source.Play();
                }
            }
            if (source.isPlaying)
            {
                position = Vector3.Lerp(position, target, 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime));
                source.transform.position = position;
                source.volume = Mathf.MoveTowards(source.volume, audible ? volume : 0, Time.unscaledDeltaTime * .92f);
                if (!audible && source.volume <= 0) source.Stop();
            }
            yield return null;
        }
        source.Stop();
    }

    void PlayWade(float energy)
    {
        int step = Random.Range(0, wading.Length - (previousSplash < 0 ? 0 : 1));
        if (previousSplash >= 0 && step >= previousSplash) ++step;
        previousSplash = step;
        movementAudio.PlayOneShot(wading[step], Mathf.Lerp(.55f, .93f, energy));
    }
}
