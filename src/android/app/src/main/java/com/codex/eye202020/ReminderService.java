package com.codex.eye202020;

import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;

public final class ReminderService extends Service {
    private static final String ACTION_START = "com.codex.eye202020.START_SERVICE";
    private static final long MIN_TICK_MS = 5_000L;
    private static final long MAX_TICK_MS = 60_000L;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable tickTask = new Runnable() {
        @Override
        public void run() {
            checkReminderState();
            scheduleTick();
        }
    };

    static void ensureRunning(Context context) {
        Intent intent = new Intent(context.getApplicationContext(), ReminderService.class);
        intent.setAction(ACTION_START);
        try {
            if (Build.VERSION.SDK_INT >= 26) {
                context.getApplicationContext().startForegroundService(intent);
            } else {
                context.getApplicationContext().startService(intent);
            }
        } catch (RuntimeException ignored) {
            // Some Android builds block background starts; the alarm receiver will retry later.
        }
    }

    static void showDueReminder(Context context) {
        long now = System.currentTimeMillis();
        if (Settings.restingUntil(context) > now) {
            ensureRunning(context);
            return;
        }

        boolean alreadyWaiting = Settings.isWaitingForRest(context);
        Settings.setWaitingForRest(context, true);
        Settings.setRestingUntil(context, 0L);
        NotificationHelper.showReminder(context);
        if (!alreadyWaiting) {
            CanonSound.playNeedRest();
        }
        ensureRunning(context);
    }

    static void markRestStarted(Context context, int seconds) {
        NotificationHelper.cancelReminder(context);
        Settings.setWaitingForRest(context, false);
        Settings.setRestingUntil(context, System.currentTimeMillis() + Math.max(1, seconds) * 1000L);
        ensureRunning(context);
    }

    static void scheduleNext(Context context) {
        NotificationHelper.cancelReminder(context);
        ReminderScheduler.scheduleNext(context);
    }

    static void scheduleSnooze(Context context) {
        NotificationHelper.cancelReminder(context);
        ReminderScheduler.scheduleSnooze(context);
    }

    @Override
    public void onCreate() {
        super.onCreate();
        NotificationHelper.createChannels(this);
        startForeground(NotificationHelper.SERVICE_NOTIFICATION_ID, NotificationHelper.buildServiceNotification(this));
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        NotificationHelper.createChannels(this);
        scheduleTick();
        return START_STICKY;
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override
    public void onDestroy() {
        handler.removeCallbacks(tickTask);
        super.onDestroy();
    }

    private void checkReminderState() {
        long now = System.currentTimeMillis();
        long restingUntil = Settings.restingUntil(this);
        if (restingUntil > now) {
            return;
        }

        if (restingUntil > 0L && Settings.nextReminderAt(this) <= now) {
            ReminderScheduler.scheduleNext(this);
            return;
        }

        if (Settings.isWaitingForRest(this)) {
            return;
        }

        long nextAt = Settings.nextReminderAt(this);
        if (nextAt <= 0L) {
            ReminderScheduler.scheduleNext(this);
        } else if (now >= nextAt) {
            showDueReminder(this);
        }
    }

    private void scheduleTick() {
        handler.removeCallbacks(tickTask);

        long now = System.currentTimeMillis();
        long delay = MAX_TICK_MS;
        long restingUntil = Settings.restingUntil(this);
        long nextAt = Settings.nextReminderAt(this);

        if (restingUntil > now) {
            delay = clamp(restingUntil - now + 1_000L, MIN_TICK_MS, MAX_TICK_MS);
        } else if (!Settings.isWaitingForRest(this) && nextAt > 0L) {
            delay = clamp(nextAt - now, MIN_TICK_MS, MAX_TICK_MS);
        }

        handler.postDelayed(tickTask, delay);
    }

    private static long clamp(long value, long min, long max) {
        return Math.max(min, Math.min(max, value));
    }
}
