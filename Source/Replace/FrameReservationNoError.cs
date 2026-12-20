using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using System.Reflection.Emit;
using Verse;
using Verse.AI;

namespace Replace_Stuff.Replace
{
	[HarmonyPatch]
	static class FrameReservationNoError
	{
		static MethodBase TargetMethod() => typeof(Toils_Construct).GetNestedTypes(AccessTools.all)
			.SelectMany(type => AccessTools.GetDeclaredMethods(type))
			.FirstOrDefault(method => method.Name.Contains(nameof(Toils_Construct.MakeSolidThingFromBlueprintIfNecessary)));

		static bool Prepare()
		{
			if (TargetMethod() != null) return true;

			Verse.Log.Warning("[Replace Stuff] Couldn't find the frame creation toil, so skipping its reservation patch");
			return false;
		}

		static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var reserve = AccessTools.Method(typeof(ReservationUtility), nameof(ReservationUtility.Reserve));
			
			var matcher = new CodeMatcher(instructions);
			matcher.MatchEndForward([
				new CodeMatch(OpCodes.Ldc_I4_1),
				new CodeMatch(OpCodes.Ldc_I4_0),
				new CodeMatch(OpCodes.Call, reserve)
			]);

			if (matcher.IsInvalid)
			{
				Verse.Log.Error("Unable to find Reservation call to remove error");
				return instructions;
			}

			matcher.InstructionAt(-2).opcode = OpCodes.Ldc_I4_0;

			return matcher.Instructions();
		}
	}
}
