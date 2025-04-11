using UnityEngine;
using System;
using System.IO;

public static class WavUtility
{
    public static byte[] FromAudioClip(AudioClip clip)
    {
        using (MemoryStream stream = new MemoryStream())
        {
            BinaryWriter writer = new BinaryWriter(stream);
            writer.Write(new char[] { 'R', 'I', 'F', 'F' });
            writer.Write(0);
            writer.Write(new char[] { 'W', 'A', 'V', 'E' });

            writer.Write(new char[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * sizeof(short));
            writer.Write((short)(clip.channels * sizeof(short)));
            writer.Write((short)16);

            writer.Write(new char[] { 'd', 'a', 't', 'a' });
            writer.Write(0);

            float[] samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            foreach (float sample in samples)
            {
                writer.Write((short)(sample * short.MaxValue));
            }

            return stream.ToArray();
        }
    }
}
