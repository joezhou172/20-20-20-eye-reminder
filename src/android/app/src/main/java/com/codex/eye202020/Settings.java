package com.codex.eye202020;

import android.content.Context;
import android.content.SharedPreferences;

final class Settings {
    static final String PREFS = "eye_202020_settings";
    private static final String KEY_INTERVAL = "interval_minutes";
    private static final String KEY_REST = "rest_seconds";
    private static final String KEY_SNOOZE = "snooze_minutes";
    private static final String KEY_NEXT_REMINDER_AT = "next_reminder_at";
    private static final String KEY_WAITING_FOR_REST = "waiting_for_rest";
    private static final String KEY_RESTING_UNTIL = "resting_until";

    private Settings() {}

    static int intervalMinutes(Context context) {
        return clamp(prefs(context).getInt(KEY_INTERVAL, 20), 1, 180);
    }

    static int restSeconds(Context context) {
        return clamp(prefs(context).getInt(KEY_REST, 20), 5, 600);
    }

    static int snoozeMinutes(Context context) {
        return clamp(prefs(context).getInt(KEY_SNOOZE, 5), 1, 60);
    }

    static long nextReminderAt(Context context) {
        return prefs(context).getLong(KEY_NEXT_REMINDER_AT, 0L);
    }

    static void setNextReminderAt(Context context, long value) {
        prefs(context).edit().putLong(KEY_NEXT_REMINDER_AT, value).apply();
    }

    static boolean isWaitingForRest(Context context) {
        return prefs(context).getBoolean(KEY_WAITING_FOR_REST, false);
    }

    static void setWaitingForRest(Context context, boolean value) {
        prefs(context).edit().putBoolean(KEY_WAITING_FOR_REST, value).apply();
    }

    static long restingUntil(Context context) {
        return prefs(context).getLong(KEY_RESTING_UNTIL, 0L);
    }

    static void setRestingUntil(Context context, long value) {
        prefs(context).edit().putLong(KEY_RESTING_UNTIL, value).apply();
    }

    static void clearRestState(Context context) {
        prefs(context).edit()
            .putBoolean(KEY_WAITING_FOR_REST, false)
            .putLong(KEY_RESTING_UNTIL, 0L)
            .apply();
    }

    static void saveTiming(Context context, int intervalMinutes, int restSeconds) {
        prefs(context).edit()
            .putInt(KEY_INTERVAL, clamp(intervalMinutes, 1, 180))
            .putInt(KEY_REST, clamp(restSeconds, 5, 600))
            .apply();
    }

    private static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    private static int clamp(int value, int min, int max) {
        return Math.max(min, Math.min(max, value));
    }
}
