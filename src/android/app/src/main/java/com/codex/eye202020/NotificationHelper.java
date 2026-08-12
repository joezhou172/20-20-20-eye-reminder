package com.codex.eye202020;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.os.Build;

final class NotificationHelper {
    private static final String REMINDER_CHANNEL_ID = "eye_202020_reminders";
    private static final String SERVICE_CHANNEL_ID = "eye_202020_status";
    static final int SERVICE_NOTIFICATION_ID = 202019;
    private static final int REMINDER_NOTIFICATION_ID = 202020;

    private NotificationHelper() {}

    static void createChannel(Context context) {
        createChannels(context);
    }

    static void createChannels(Context context) {
        if (Build.VERSION.SDK_INT < 26) {
            return;
        }

        NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null) {
            return;
        }

        NotificationChannel reminderChannel = new NotificationChannel(
            REMINDER_CHANNEL_ID,
            "20-20-20 护眼提醒",
            NotificationManager.IMPORTANCE_HIGH);
        reminderChannel.setDescription("到点提醒，但休息需要手动确认开始");
        reminderChannel.setSound(null, null);
        manager.createNotificationChannel(reminderChannel);

        NotificationChannel serviceChannel = new NotificationChannel(
            SERVICE_CHANNEL_ID,
            "护眼提醒后台运行",
            NotificationManager.IMPORTANCE_MIN);
        serviceChannel.setDescription("保持提醒服务运行，不弹窗、不抢焦点");
        serviceChannel.setSound(null, null);
        serviceChannel.setShowBadge(false);
        manager.createNotificationChannel(serviceChannel);
    }

    static void showReminder(Context context) {
        NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null) {
            return;
        }

        PendingIntent startRest = PendingIntent.getActivity(
            context,
            202021,
            new Intent(context, MainActivity.class).setAction(MainActivity.ACTION_START_REST),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        PendingIntent snooze = PendingIntent.getBroadcast(
            context,
            202022,
            new Intent(context, ReminderReceiver.class).setAction(ReminderReceiver.ACTION_SNOOZE),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        PendingIntent skip = PendingIntent.getBroadcast(
            context,
            202023,
            new Intent(context, ReminderReceiver.class).setAction(ReminderReceiver.ACTION_SKIP),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        Notification.Builder builder = Build.VERSION.SDK_INT >= 26
            ? new Notification.Builder(context, REMINDER_CHANNEL_ID)
            : new Notification.Builder(context);

        builder.setSmallIcon(R.drawable.ic_launcher)
            .setContentTitle("该让眼睛休息了")
            .setContentText("点击“开始休息”后才会开始 20 秒倒计时。")
            .setContentIntent(startRest)
            .setAutoCancel(false)
            .setOngoing(false)
            .setOnlyAlertOnce(true)
            .setCategory(Notification.CATEGORY_REMINDER)
            .addAction(R.drawable.ic_launcher, "开始休息", startRest)
            .addAction(R.drawable.ic_launcher, "稍后 5 分钟", snooze)
            .addAction(R.drawable.ic_launcher, "跳过本次", skip);

        if (Build.VERSION.SDK_INT >= 26) {
            builder.setTimeoutAfter(0);
        } else {
            builder.setPriority(Notification.PRIORITY_HIGH);
            builder.setDefaults(0);
        }

        manager.notify(REMINDER_NOTIFICATION_ID, builder.build());
    }

    static Notification buildServiceNotification(Context context) {
        PendingIntent openApp = PendingIntent.getActivity(
            context,
            202024,
            new Intent(context, MainActivity.class),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        Notification.Builder builder = Build.VERSION.SDK_INT >= 26
            ? new Notification.Builder(context, SERVICE_CHANNEL_ID)
            : new Notification.Builder(context);

        builder.setSmallIcon(R.drawable.ic_launcher)
            .setContentTitle("护眼提醒运行中")
            .setContentText("后台保持计时，到点只发通知，不打断当前操作。")
            .setContentIntent(openApp)
            .setOngoing(true)
            .setShowWhen(false)
            .setOnlyAlertOnce(true)
            .setCategory(Notification.CATEGORY_STATUS);

        if (Build.VERSION.SDK_INT < 26) {
            builder.setPriority(Notification.PRIORITY_MIN);
            builder.setDefaults(0);
        }

        return builder.build();
    }

    static void cancel(Context context) {
        cancelReminder(context);
    }

    static void cancelReminder(Context context) {
        NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager != null) {
            manager.cancel(REMINDER_NOTIFICATION_ID);
        }
    }
}
