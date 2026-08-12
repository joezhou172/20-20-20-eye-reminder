package com.codex.eye202020;

import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;

final class CanonSound {
    private static final int SAMPLE_RATE = 44100;

    private CanonSound() {}

    static void playNeedRest() {
        play(new Note(587.33, 0.00, 0.34, 0.18),
            new Note(440.00, 0.21, 0.36, 0.16),
            new Note(493.88, 0.43, 0.36, 0.15),
            new Note(369.99, 0.65, 0.34, 0.14));
    }

    static void playFinished() {
        play(new Note(440.00, 0.00, 0.32, 0.15),
            new Note(587.33, 0.22, 0.32, 0.14),
            new Note(739.99, 0.44, 0.34, 0.13),
            new Note(880.00, 0.66, 0.32, 0.11));
    }

    private static void play(Note... notes) {
        new Thread(() -> {
            byte[] pcm = createPcm(notes);
            AudioTrack track = new AudioTrack(
                AudioManager.STREAM_MUSIC,
                SAMPLE_RATE,
                AudioFormat.CHANNEL_OUT_MONO,
                AudioFormat.ENCODING_PCM_16BIT,
                pcm.length,
                AudioTrack.MODE_STATIC);
            try {
                track.write(pcm, 0, pcm.length);
                track.play();
                Thread.sleep(1150);
            } catch (Exception ignored) {
            } finally {
                track.release();
            }
        }, "canon-piano-sound").start();
    }

    private static byte[] createPcm(Note[] notes) {
        int sampleCount = SAMPLE_RATE;
        byte[] bytes = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++) {
            double time = i / (double) SAMPLE_RATE;
            double value = 0.0;
            for (Note note : notes) {
                double local = time - note.start;
                if (local < 0 || local > note.duration) {
                    continue;
                }
                value += piano(note.frequency, local, note.duration) * note.volume;
            }
            value *= masterEnvelope(time);
            value = Math.max(-0.82, Math.min(0.82, value));
            short sample = (short) (value * Short.MAX_VALUE);
            bytes[i * 2] = (byte) (sample & 0xff);
            bytes[i * 2 + 1] = (byte) ((sample >> 8) & 0xff);
        }
        return bytes;
    }

    private static double piano(double frequency, double time, double duration) {
        double phase = 2.0 * Math.PI * frequency * time;
        double value = Math.sin(phase) * 0.78
            + Math.sin(phase * 2.0) * 0.22
            + Math.sin(phase * 3.0) * 0.12
            + Math.sin(phase * 4.0) * 0.06;
        return value * pianoEnvelope(time, duration);
    }

    private static double pianoEnvelope(double time, double duration) {
        double attack = smooth(Math.min(1.0, time / 0.018));
        double decay = Math.exp(-4.2 * time);
        double release = smooth(Math.min(1.0, Math.max(0.0, (duration - time) / 0.11)));
        return attack * decay * release;
    }

    private static double masterEnvelope(double time) {
        double attack = smooth(Math.min(1.0, time / 0.020));
        double release = smooth(Math.min(1.0, Math.max(0.0, (1.0 - time) / 0.080)));
        return attack * release;
    }

    private static double smooth(double x) {
        x = Math.max(0.0, Math.min(1.0, x));
        return x * x * (3.0 - 2.0 * x);
    }

    private static final class Note {
        final double frequency;
        final double start;
        final double duration;
        final double volume;

        Note(double frequency, double start, double duration, double volume) {
            this.frequency = frequency;
            this.start = start;
            this.duration = duration;
            this.volume = volume;
        }
    }
}
