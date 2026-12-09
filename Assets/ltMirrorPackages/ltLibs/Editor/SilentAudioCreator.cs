using System.IO;
using UnityEditor;
using UnityEngine;

public static class SilentAudioCreator
{
    public static void CreateAndSave(string path, float duration)
    {
        int sampleRate = 44100;

        AudioClip clip = CreateSilentClip(duration, sampleRate);

        //string path = "Assets/SilentAudio.wav";
        SaveWav(path, clip);

        AssetDatabase.Refresh();

        Debug.Log($"Saved silent audio: {path}");
    }

    public static AudioClip CreateSilentClip(float duration, int sampleRate)
    {
        int samples = Mathf.CeilToInt(duration * sampleRate);

        AudioClip clip = AudioClip.Create("Silent", samples, 1, sampleRate, false);

        float[] data = new float[samples]; // zeros
        clip.SetData(data, 0);

        return clip;
    }

    public static void SaveWav(string path, AudioClip clip)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        using (FileStream fs = new FileStream(path, FileMode.Create))
        using (BinaryWriter writer = new BinaryWriter(fs))
        {
            int sampleCount = clip.samples * clip.channels;
            float[] samples = new float[sampleCount];
            clip.GetData(samples, 0);

            int byteRate = clip.frequency * clip.channels * 2;

            // RIFF header
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + sampleCount * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));

            // fmt chunk
            writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(byteRate);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);

            // data chunk
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(sampleCount * 2);

            // Convert float [-1,1] → short
            foreach (var sample in samples)
            {
                short value = (short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue);
                writer.Write(value);
            }
        }
    }
}