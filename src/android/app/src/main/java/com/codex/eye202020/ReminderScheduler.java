package com.codex.eye202020;

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;

final class ReminderScheduler {
    private ReminderScheduler() {}

    static void ensureScheduled(Context context) {
        if (Settings.nextReminderAt(context) <= 0L && !Settings.isWaitingForRest(context) && Settings.restingUntil(context) <= System.currentTimeMillis()) {
            scheduleNext(context);
            return;
        }

        scheduleSaved(context);
        ReminderService.ensureRunning(context);
    }

    static void scheduleNext(Context context) {
        scheduleMinutes(context, Settings.intervalMinutes(context));
    }

    static void scheduleSnooze(Context context) {
        scheduleMinutes(context, Settings.snoozeMinutes(context));
    }

    static void scheduleMinutes(Context context, int minutes) {
        long triggerAt = System.currentTimeMillis() + Math.max(1, minutes) * 60_000L;
        Settings.setNextReminderAt(context, triggerAt);
        Settings.clearRestState(context);
        scheduleSaved(context);
        ReminderService.ensureRunning(context);
    }

    static void scheduleSaved(Context context) {
        AlarmManager alarm = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        if (alarm == null) {
            return;
        }

        Intent intent = new Intent(context, ReminderReceiver.class);
        intent.setAction(ReminderReceiver.ACTION_REMIND);
        PendingIntent pendingIntent = PendingIntent.getBroadcast(
            context,
            202020,
            intent,
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        long savedAt = Settings.nextReminderAt(context);
        if (savedAt <= 0L) {
            return;
        }

        long triggerAt = Math.max(System.currentTimeMillis() + 15_000L, savedAt);
        alarm.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, triggerAt, pendingIntent);
    }
}
