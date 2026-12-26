# PvP observed cooldown tracker

In the PvP Spell Tracker tab, select each status effect and enter the ability's expected cooldown in seconds. Multiple slots are supported. The overlay displays ACTIVE while the target has that status, CD with an estimated remaining timer after the status was first observed, and READY* when the estimated cooldown finishes. UNKNOWN means no activation has been observed for that target in this session.

Important: This is **not authoritative enemy action cooldown tracking**. It can only infer an ability use from a visible status effect. Abilities without visible statuses cannot be detected; status refreshes, missed observations, charges, cooldown reductions, death, and target/entity reuse can invalidate estimates. The plugin does not inspect hidden enemy cooldowns or read network packets. Cooldowns are per observed entity and reset on plugin reload. READY* means estimated ready, not verified available.

This source package has not been compiled or runtime-tested; build with the Dalamud API 15 SDK and test in-game.
