using UnityEngine;

namespace FatFishStudent
{
    // 原版学生骨架相对 role00 的绑定姿态（从 Model_StudentNPC.prefab 导出）
    public static class BoneRest
    {
        public readonly struct Entry
        {
            public readonly string Source;
            public readonly string Target;
            public readonly Quaternion Rest;

            public Entry(string source, string target, Quaternion rest)
            {
                Source = source;
                Target = target;
                Rest = rest;
            }
        }

        public static readonly Entry[] Entries = new Entry[]
        {
            new Entry("gupen", "hips", new Quaternion(-4.329781922960459e-17f, 0.7071070394237917f, 0.7071066179553587f, -4.329779342210585e-17f)),
            new Entry("spine1", "spine", new Quaternion(-0.031796087570312104f, 1.990114362847826e-07f, -6.331104679394022e-09f, -0.9994944237656598f)),
            new Entry("spine2", "chest", new Quaternion(0.02091639273325202f, 3.1078669849518497e-07f, -1.121146347896761e-08f, -0.9997812946444011f)),
            new Entry("neck", "neck", new Quaternion(-0.0020763444584990798f, 3.142122443783125e-07f, -7.534009740974337e-09f, -0.9999979205081191f)),
            new Entry("head", "head", new Quaternion(0.01082039223418041f, 1.931292090102872e-07f, -8.327597353164009e-09f, -0.9999415499665804f)),
            new Entry("shoulder.L", "leftShoulder", new Quaternion(0.6284376786908636f, -0.4502235034362819f, -0.3503641064984489f, -0.5287817781009738f)),
            new Entry("upper_arm.L", "leftUpperArm", new Quaternion(0.020839598798845227f, 0.020840677080061543f, -0.7067997427119952f, -0.7067996560924998f)),
            new Entry("forearm.L", "leftLowerArm", new Quaternion(-0.028206383150467473f, -0.028205855387558543f, -0.706544101647143f, -0.7065440873542498f)),
            new Entry("shouzhang2.L", "leftHand", new Quaternion(-5.479088890925077e-07f, -8.429360470740832e-08f, 0.7071072923050279f, 0.7071063650741098f)),
            new Entry("shizhi1.L", "leftIndexProximal", new Quaternion(-5.788991498945073e-07f, -1.1528391069548505e-07f, 0.7071072892249087f, 0.7071063619939728f)),
            new Entry("shizhi2.L", "leftIndexIntermediate", new Quaternion(-5.639216417718806e-07f, -1.003063941351634e-07f, 0.7071072892248983f, 0.7071063619939979f)),
            new Entry("zhongzhi1.L", "leftMiddleProximal", new Quaternion(-5.570179676395171e-07f, -9.340265560986438e-08f, 0.707107292305003f, 0.7071063650741267f)),
            new Entry("zhongzhi2.L", "leftMiddleIntermediate", new Quaternion(-5.548549526501745e-07f, -9.123964117563332e-08f, 0.7071072923050021f, 0.7071063650741294f)),
            new Entry("xiaozhi1.L", "leftLittleProximal", new Quaternion(-5.582335235176927e-07f, -9.46182922567651e-08f, 0.7071072933531031f, 0.7071063661222603f)),
            new Entry("xiaozhi2.L", "leftLittleIntermediate", new Quaternion(-5.475989052761143e-07f, -8.398366785344891e-08f, 0.7071072933531032f, 0.7071063661222698f)),
            new Entry("muzhi.L", "leftThumbProximal", new Quaternion(0.5117549217497821f, 0.10258174021331351f, 0.6341712274255573f, 0.5704480709729274f)),
            new Entry("shoulder.R", "rightShoulder", new Quaternion(0.6284375681026731f, 0.450223549236728f, 0.3503641564890865f, -0.5287816872173837f)),
            new Entry("upper_arm.R", "rightUpperArm", new Quaternion(0.02083966281837596f, -0.020840854742014914f, 0.7067997367710785f, -0.7067996082641309f)),
            new Entry("forearm.R", "rightLowerArm", new Quaternion(-0.028206711800355666f, 0.02820608483689052f, 0.7065440811202416f, -0.7065440103391539f)),
            new Entry("shouzhang2.R", "rightHand", new Quaternion(-1.5172864699652955e-06f, 1.0958180369224912e-06f, -0.7071072923053293f, 0.7071063650738211f)),
            new Entry("shizhi1.R", "rightIndexProximal", new Quaternion(-1.5172864450407886e-06f, 1.0958180427511621e-06f, -0.7071072871488253f, 0.7071063599172884f)),
            new Entry("shizhi2.R", "rightIndexIntermediate", new Quaternion(-1.5428006653328552e-06f, 1.1213323428682642e-06f, -0.7071072871487993f, 0.70710635991722f)),
            new Entry("zhongzhi1.R", "rightMiddleProximal", new Quaternion(-1.5081774989988972e-06f, 1.0867090668997825e-06f, -0.7071072923053621f, 0.7071063650738221f)),
            new Entry("zhongzhi2.R", "rightMiddleIntermediate", new Quaternion(-1.5103405701100137e-06f, 1.0888721924118272e-06f, -0.7071072923053612f, 0.7071063650738149f)),
            new Entry("xiaozhi1.R", "rightLittleProximal", new Quaternion(-1.4553385819238152e-06f, 1.0338700724976668e-06f, -0.7071073122828916f, 0.7071063850514054f)),
            new Entry("xiaozhi2.R", "rightLittleIntermediate", new Quaternion(-1.4659732732180686e-06f, 1.044504790159717e-06f, -0.7071073122828848f, 0.7071063850513748f)),
            new Entry("muzhi.R", "rightThumbProximal", new Quaternion(0.5117539251773047f, -0.1025808653456789f, -0.6341719941554764f, 0.5704482490249205f)),
            new Entry("thigh.L", "leftUpperLeg", new Quaternion(-0.9997584999095732f, -4.277517330900106e-09f, 1.94565439734913e-07f, -0.02198026024786537f)),
            new Entry("shin.L", "leftLowerLeg", new Quaternion(-0.9994056961897473f, -7.706956014127646e-09f, 7.596019242621756e-08f, 0.03447364674670733f)),
            new Entry("foot.L", "leftFoot", new Quaternion(-0.8343793342716905f, 3.6459520407129507e-07f, 4.144149435055129e-07f, -0.5511907329825014f)),
            new Entry("toe.L", "leftToes", new Quaternion(1.3399792637046913e-08f, -0.7071068055974301f, -0.7071068721129352f, -7.116688498596917e-08f)),
            new Entry("thigh.R", "rightUpperLeg", new Quaternion(-0.9997584999095732f, -1.2623073333413464e-07f, -3.1655753344716253e-07f, -0.02198026024786537f)),
            new Entry("shin.R", "rightLowerLeg", new Quaternion(-0.9994056962716477f, -1.160263328593059e-07f, -1.9068867862449586e-07f, 0.03447365047108819f)),
            new Entry("foot.R", "rightFoot", new Quaternion(-0.8343793342716905f, -2.853273080861302e-07f, -5.344089598092016e-07f, -0.5511907329825014f)),
            new Entry("toe.R", "rightToes", new Quaternion(8.474101731792267e-08f, -0.7071068428970682f, -0.7071068474728566f, -2.169183814957763e-08f)),
        };
    }
}
