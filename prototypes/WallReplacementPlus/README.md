# Wall Replacement Plus prototype

Authors — 宋之前先唐完 & GPT sol 6.2

On a modded RimWorld 1.7.5026 rev1164 game, existing walls changed material successfully, but the construction job repeatedly threw a NullReferenceException as the replacement finished. The original Player.log search found 53 matching wall replacement job errors. Both retained examples had reference D712E5DC.

```text
System.NullReferenceException: Object reference not set to an instance of an object.
[Ref D712E5DC]
   at RimWorld.Frame.CompleteConstruction(Pawn worker) in Assembly-CSharp.dll:token 0x600a965+0x59
   at RimWorld.JobDriver_ConstructFinishFrame.<>c__DisplayClass8_0.<MakeNewToils>b__1(Int32 delta) in Assembly-CSharp.dll:token 0x6010d72+0x1a8
```

A working hypothesis is that some completion code expects a normal frame or a live reference after the replacement has finalized. Replace Stuff applies the replacement, clears the materials and destroys its temporary frame. Vanilla Expanded Framework, Vanilla Skills Expanded, Vehicle Framework and Raven Race also patch the completion method in the reported save. The trace leaves the null reference and responsible patch undetermined. The report comes from a multi-mod save, and a minimal reproduction remains open.

The standalone prototype gives player-owned vanilla walls their own designation and construction job. The job delivers the new material, updates the existing wall in place, keeps its hit point ratio and returns the old material. Its wall-specific completion path bypasses Frame.CompleteConstruction. This directory holds the source, XML and interface assets for review. It requires compilation to run as a standalone mod.
