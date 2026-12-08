using UnityEngine;

namespace PenguinStudent;

public static class BoneRest
{
	public readonly struct Entry
	{
		public readonly string Source;

		public readonly string Target;

		public readonly Quaternion Rest;

		public Entry(string source, string target, Quaternion rest)
		{
			//IL_000f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0010: Unknown result type (might be due to invalid IL or missing references)
			Source = source;
			Target = target;
			Rest = rest;
		}
	}

	public static readonly Entry[] Entries = new Entry[35]
	{
		new Entry("gupen", "hips", new Quaternion(-4.329782E-17f, 0.70710707f, 0.7071066f, -4.3297793E-17f)),
		new Entry("spine1", "spine", new Quaternion(-0.031796087f, 1.9901144E-07f, -6.3311045E-09f, -0.99949443f)),
		new Entry("spine2", "chest", new Quaternion(0.020916393f, 3.107867E-07f, -1.1211464E-08f, -0.9997813f)),
		new Entry("neck", "neck", new Quaternion(-0.0020763446f, 3.1421226E-07f, -7.53401E-09f, -0.9999979f)),
		new Entry("head", "head", new Quaternion(0.0108203925f, 1.9312921E-07f, -8.327597E-09f, -0.9999415f)),
		new Entry("shoulder.L", "leftShoulder", new Quaternion(0.6284377f, -0.4502235f, -0.35036412f, -0.5287818f)),
		new Entry("upper_arm.L", "leftUpperArm", new Quaternion(0.020839598f, 0.020840677f, -0.70679975f, -0.7067996f)),
		new Entry("forearm.L", "leftLowerArm", new Quaternion(-0.028206384f, -0.028205855f, -0.7065441f, -0.7065441f)),
		new Entry("shouzhang2.L", "leftHand", new Quaternion(-5.479089E-07f, -8.42936E-08f, 0.7071073f, 0.70710635f)),
		new Entry("shizhi1.L", "leftIndexProximal", new Quaternion(-5.788992E-07f, -1.1528391E-07f, 0.7071073f, 0.70710635f)),
		new Entry("shizhi2.L", "leftIndexIntermediate", new Quaternion(-5.639216E-07f, -1.00306394E-07f, 0.7071073f, 0.70710635f)),
		new Entry("zhongzhi1.L", "leftMiddleProximal", new Quaternion(-5.57018E-07f, -9.3402654E-08f, 0.7071073f, 0.70710635f)),
		new Entry("zhongzhi2.L", "leftMiddleIntermediate", new Quaternion(-5.54855E-07f, -9.123964E-08f, 0.7071073f, 0.70710635f)),
		new Entry("xiaozhi1.L", "leftLittleProximal", new Quaternion(-5.582335E-07f, -9.4618294E-08f, 0.7071073f, 0.70710635f)),
		new Entry("xiaozhi2.L", "leftLittleIntermediate", new Quaternion(-5.475989E-07f, -8.3983664E-08f, 0.7071073f, 0.70710635f)),
		new Entry("muzhi.L", "leftThumbProximal", new Quaternion(0.51175493f, 0.10258174f, 0.63417125f, 0.5704481f)),
		new Entry("shoulder.R", "rightShoulder", new Quaternion(0.6284376f, 0.45022354f, 0.35036415f, -0.5287817f)),
		new Entry("upper_arm.R", "rightUpperArm", new Quaternion(0.020839663f, -0.020840855f, 0.70679975f, -0.7067996f)),
		new Entry("forearm.R", "rightLowerArm", new Quaternion(-0.028206712f, 0.028206084f, 0.7065441f, -0.706544f)),
		new Entry("shouzhang2.R", "rightHand", new Quaternion(-1.5172865E-06f, 1.095818E-06f, -0.7071073f, 0.70710635f)),
		new Entry("shizhi1.R", "rightIndexProximal", new Quaternion(-1.5172865E-06f, 1.095818E-06f, -0.7071073f, 0.70710635f)),
		new Entry("shizhi2.R", "rightIndexIntermediate", new Quaternion(-1.5428006E-06f, 1.1213324E-06f, -0.7071073f, 0.70710635f)),
		new Entry("zhongzhi1.R", "rightMiddleProximal", new Quaternion(-1.5081775E-06f, 1.0867091E-06f, -0.7071073f, 0.70710635f)),
		new Entry("zhongzhi2.R", "rightMiddleIntermediate", new Quaternion(-1.5103406E-06f, 1.0888722E-06f, -0.7071073f, 0.70710635f)),
		new Entry("xiaozhi1.R", "rightLittleProximal", new Quaternion(-1.4553386E-06f, 1.03387E-06f, -0.7071073f, 0.7071064f)),
		new Entry("xiaozhi2.R", "rightLittleIntermediate", new Quaternion(-1.4659732E-06f, 1.0445048E-06f, -0.7071073f, 0.7071064f)),
		new Entry("muzhi.R", "rightThumbProximal", new Quaternion(0.5117539f, -0.10258087f, -0.634172f, 0.5704482f)),
		new Entry("thigh.L", "leftUpperLeg", new Quaternion(-0.9997585f, -4.2775175E-09f, 1.9456544E-07f, -0.02198026f)),
		new Entry("shin.L", "leftLowerLeg", new Quaternion(-0.9994057f, -7.706956E-09f, 7.5960195E-08f, 0.034473646f)),
		new Entry("foot.L", "leftFoot", new Quaternion(-0.8343793f, 3.645952E-07f, 4.1441496E-07f, -0.55119073f)),
		new Entry("toe.L", "leftToes", new Quaternion(1.3399792E-08f, -0.7071068f, -0.7071069f, -7.116689E-08f)),
		new Entry("thigh.R", "rightUpperLeg", new Quaternion(-0.9997585f, -1.2623073E-07f, -3.1655753E-07f, -0.02198026f)),
		new Entry("shin.R", "rightLowerLeg", new Quaternion(-0.9994057f, -1.16026335E-07f, -1.9068868E-07f, 0.03447365f)),
		new Entry("foot.R", "rightFoot", new Quaternion(-0.8343793f, -2.853273E-07f, -5.3440897E-07f, -0.55119073f)),
		new Entry("toe.R", "rightToes", new Quaternion(8.474102E-08f, -0.7071068f, -0.7071068f, -2.1691838E-08f))
	};
}
