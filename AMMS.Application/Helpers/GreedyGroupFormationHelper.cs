using AMMS.Shared.DTOs.Estimates;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AMMS.Application.Helpers
{
    // Hinh thanh nhom san xuat theo thuat toan THAM LAM (greedy) toi thieu hoa chi phi setup.
    //
    // Boi canh nghiep vu (MES batch formation):
    // - Cac cong doan dung chung (PHU / CAN / BOI) co chi phi SETUP co dinh moi lan chay may
    //   (nap keo, chinh truc can, doi rulo mang, thay khuon...) khong phu thuoc san luong.
    // - Gop n don vao cung 1 lan chay => chi tra setup 1 LAN thay vi n lan:
    //   Tiet kiem = setupCost * (n - 1).
    // - Doi lai phai dung CUNG loai vat tu (keo / mang / song). Neu khac phai doi vat tu
    //   giua cac don => phat sinh chi phi changeover va rui ro lan vat tu.
    //
    // Thuat toan (greedy cho bai toan weighted set packing):
    // 1. Sap xep don theo ngay giao (EDD - Earliest Due Date).
    // 2. Lay don som nhat chua ghep lam SEED cua batch moi.
    // 3. Duyet don con lai, chon don co LOI ICH BIEN LON NHAT:
    //        marginal = SUM setup(cong doan chung) - SUM changeover(vat tu bi lech)
    //    Chi ket nap khi marginal > 0 va batch chua dat gioi han.
    // 4. Khong con don mang lai loi ich duong => dong batch, lap lai buoc 2.
    // 5. Batch >= 2 don => du dieu kien gop that.
    // Do phuc tap O(n^2 * k), n = so don, k = so cong doan ghep duoc.
    public static class GreedyGroupFormationHelper
    {
        // Chi phi setup mac dinh (phut) cho tung cong doan gop duoc.
        // Uu tien lay tu GroupingConfig (DB) neu duoc truyen vao.
        public static int GetDefaultSetupMinutes(string? processCode, GroupingConfig? cfg = null)
        {
            if (cfg != null)
                return cfg.GetSetupMinutes(processCode);

            return (processCode ?? "").Trim().ToUpperInvariant() switch
            {
                "PHU" => 25,   // nap/thay keo phu + chinh truc
                "CAN" => 30,   // thay rulo mang can + chinh nhiet
                "CAN_MANG" => 30,
                "BOI" => 20,   // nap keo boi + can song
                _ => 15
            };
        }

        // Chi phi doi vat tu (phut) khi 2 don dung vat tu khac nhau o cung 1 cong doan.
        // Ve sinh + nap lai vat tu dat hon setup thuong.
        public static int GetChangeoverPenaltyMinutes(string? processCode, GroupingConfig? cfg = null)
        {
            if (cfg != null)
                return cfg.GetChangeoverMinutes(processCode);

            return (processCode ?? "").Trim().ToUpperInvariant() switch
            {
                "PHU" => 35,
                "CAN" => 40,
                "CAN_MANG" => 40,
                "BOI" => 30,
                _ => 25
            };
        }

        // Uoc luong loi ich khi ghep them 1 don vao batch (don vi: phut setup tiet kiem).
        // <= 0 nghia la khong nen ghep.
        public static double EstimateMarginalSaving(
            IReadOnlyCollection<string> groupCodes,
            IReadOnlyDictionary<string, string> materialKeysOfCandidate,
            IReadOnlyList<IReadOnlyDictionary<string, string>> materialKeysOfBatchMembers,
            Func<string, int>? setupMinutesOf = null,
            Func<string, int>? changeoverMinutesOf = null,
            GroupingConfig? cfg = null)
        {
            if (groupCodes == null || groupCodes.Count == 0)
                return 0;

            var setupOf = setupMinutesOf ?? (c => GetDefaultSetupMinutes(c, cfg));
            var changeoverOf = changeoverMinutesOf ?? (c => GetChangeoverPenaltyMinutes(c, cfg));

            double saving = 0;

            foreach (var code in groupCodes)
            {
                // Ghep them 1 don => tiet kiem dung 1 lan setup cua cong doan nay.
                saving += setupOf(code);

                if (!materialKeysOfCandidate.TryGetValue(code, out var candidateKey))
                    continue;

                // Batch da co thanh vien dung vat tu KHAC => phai doi vat tu => tru changeover.
                var hasConflict = materialKeysOfBatchMembers.Any(m =>
                    m.TryGetValue(code, out var k) &&
                    !string.Equals(k, candidateKey, StringComparison.OrdinalIgnoreCase));

                if (hasConflict)
                    saving -= changeoverOf(code);
            }

            return saving;
        }

        // Mot batch do thuat toan tham lam hinh thanh.
        public sealed class GreedyBatch<T>
        {
            public List<T> Members { get; } = new();

            // Cac cong doan dung chung duoc chon de ghep cho batch nay.
            public List<string> SharedProcessCodes { get; } = new();

            // Tong thoi gian setup tiet kiem duoc (phut) so voi chay rieng le.
            public double SavedSetupMinutes { get; set; }

            public bool IsGroupable => Members.Count >= 2 && SharedProcessCodes.Count > 0;
        }

        // Chay thuat toan tham lam de chia danh sach don thanh cac batch toi uu chi phi setup.
        public static List<GreedyBatch<T>> FormBatches<T>(
            IEnumerable<T> items,
            Func<T, DateTime> dueDateOf,
            Func<T, IReadOnlyList<string>> routeCodesOf,
            Func<string, T, string> materialKeyOf,
            IReadOnlyCollection<string> groupableCodes,
            int maxOrdersPerBatch = 8,
            double minBatchSavingMinutes = 1.0,
            GroupingConfig? cfg = null)
        {
            var result = new List<GreedyBatch<T>>();

            var pool = (items ?? Enumerable.Empty<T>())
                .Where(x => x != null)
                .OrderBy(dueDateOf)
                .ToList();

            if (pool.Count < 2 || groupableCodes == null || groupableCodes.Count == 0)
                return result;

            var groupable = groupableCodes
                .Select(c => (c ?? "").Trim().ToUpperInvariant())
                .Where(c => c.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Cache route codes da chuan hoa de tra cuu O(1)
            var routeCache = new Dictionary<T, HashSet<string>>();
            foreach (var item in pool)
            {
                routeCache[item] = routeCodesOf(item)
                    .Select(c => (c ?? "").Trim().ToUpperInvariant())
                    .Where(c => c.Length > 0)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            var remaining = new List<T>(pool);

            while (remaining.Count >= 2)
            {
                // Buoc 2: seed = don co ngay giao som nhat con lai
                var seed = remaining[0];
                var batch = new GreedyBatch<T>();
                batch.Members.Add(seed);

                var candidateCodes = groupable
                    .Where(c => routeCache[seed].Contains(c))
                    .ToList();

                var batchMaterialKeys = new List<IReadOnlyDictionary<string, string>>
                {
                    BuildMaterialKeyMap(candidateCodes, seed, materialKeyOf)
                };

                remaining.RemoveAt(0);

                GrowBatch(batch, remaining, candidateCodes, batchMaterialKeys,
                    routeCache, materialKeyOf, maxOrdersPerBatch, cfg);

                // Buoc 4: dong batch neu du dieu kien
                if (batch.Members.Count >= 2 &&
                    batch.SavedSetupMinutes >= minBatchSavingMinutes &&
                    batch.SharedProcessCodes.Count > 0)
                {
                    result.Add(batch);
                    continue;
                }

                // Khong du dieu kien gop: tra thanh vien (tru seed) ve pool cho batch khac
                for (var i = 1; i < batch.Members.Count; i++)
                    remaining.Insert(0, batch.Members[i]);
            }

            return result;
        }

        // Buoc 3: ket nap dan cac don co loi ich bien lon nhat vao batch.
        private static void GrowBatch<T>(
            GreedyBatch<T> batch,
            List<T> remaining,
            List<string> candidateCodes,
            List<IReadOnlyDictionary<string, string>> batchMaterialKeys,
            Dictionary<T, HashSet<string>> routeCache,
            Func<string, T, string> materialKeyOf,
            int maxOrdersPerBatch,
            GroupingConfig? cfg)
        {
            var codes = candidateCodes;

            while (batch.Members.Count < maxOrdersPerBatch && remaining.Count > 0)
            {
                var commonNow = codes
                    .Where(c => batch.Members.All(m => routeCache[m].Contains(c)))
                    .ToList();

                if (commonNow.Count == 0)
                    break;

                T? bestItem = default;
                double bestScore = double.NegativeInfinity;
                List<string>? bestSharedCodes = null;

                foreach (var candidate in remaining)
                {
                    var sharedIfAdded = commonNow
                        .Where(c => routeCache[candidate].Contains(c))
                        .ToList();

                    if (sharedIfAdded.Count == 0)
                        continue;

                    var candidateKeys = BuildMaterialKeyMap(sharedIfAdded, candidate, materialKeyOf);

                    var score = EstimateMarginalSaving(sharedIfAdded, candidateKeys, batchMaterialKeys, cfg: cfg);

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestItem = candidate;
                        bestSharedCodes = sharedIfAdded;
                    }
                }

                // Chi ket nap khi thuc su co loi
                if (bestItem == null || bestScore <= 0 || bestSharedCodes == null)
                    break;

                batch.Members.Add(bestItem);
                batch.SavedSetupMinutes += bestScore;
                batchMaterialKeys.Add(BuildMaterialKeyMap(bestSharedCodes, bestItem, materialKeyOf));

                codes = bestSharedCodes;
                remaining.Remove(bestItem);
            }

            if (batch.Members.Count >= 2)
            {
                batch.SharedProcessCodes.AddRange(
                    codes
                        .Where(c => batch.Members.All(m => routeCache[m].Contains(c)))
                        .OrderBy(c => c, StringComparer.OrdinalIgnoreCase));
            }
        }

        private static IReadOnlyDictionary<string, string> BuildMaterialKeyMap<T>(
            IEnumerable<string> codes,
            T item,
            Func<string, T, string> materialKeyOf)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var code in codes)
                map[code] = materialKeyOf(code, item) ?? "";

            return map;
        }
    }
}