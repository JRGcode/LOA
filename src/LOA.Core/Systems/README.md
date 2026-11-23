# Systems

One folder per system, named as in the design doc: Bands, Camp, Artifacts, Paths, Contracts, Decisions, Events, Chains, Intrigue, NpcAdventurers, StartScreen.

Each system has one `CampaignBehaviorBase` that registers its events and saves its state, plus an on/off switch in the MCM settings. Systems talk to each other through `LoaServices`, never directly. Register the behaviour in `SubModule.RegisterBehaviors`.
