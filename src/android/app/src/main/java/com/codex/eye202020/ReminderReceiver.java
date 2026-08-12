package com.codex.eye202020;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

public final class ReminderReceiver extends BroadcastReceiver {
    static final String ACTION_REMIND = "com.codex.eye202020.REMIND";
    static final String ACTION_SNOOZE = "com.codex.eye202020.SNOOZE";
    static final String ACTION_SKIP = "com.codex.eye202020.SKIP";

    @Override
    public void onReceive(Context context, Intent intent) {
        String action = intent == null ? "" : intent.getAction();
        NotificationHelper.createChannel(context);

        if (ACTION_REMIND.equals(action)) {
            ReminderService.showDueReminder(context);
        } else if (ACTION_SNOOZE.equals(action)) {
            ReminderService.scheduleSnooze(context);
        } else if (ACTION_SKIP.equals(action)) {
            ReminderService.scheduleNext(context);
        }
    }
}
