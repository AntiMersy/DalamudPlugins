# Enemy Limit Break indicator

Enable via TargetBeacon > Enemy Limit Break. Enter a visible status-effect ID associated with the specific PvP Limit Break you want to observe. The plugin remembers observed effects per target entity for the current session.

This is **not** a true enemy LB gauge tracker: standard target status data does not expose an opponent's LB charge or precise ready state. No unobserved LB is labelled ready, and the tracker does not infer recharge from a guessed fixed cooldown. A status that is not visible on the target cannot be detected by this implementation.
