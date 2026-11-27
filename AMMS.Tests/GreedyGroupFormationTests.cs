using AMMS.Application.Helpers;
using AMMS.Shared.DTOs.Estimates;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Test thuật toán ghép nhóm tham lam (GreedyGroupFormationHelper).
    /// Tập trung vào các biên dễ sai: batch quá nhỏ, vật tư lệch, giới hạn số đơn.
    /// </summary>
    public class GreedyGroupFormationTests
    {
        private sealed class Item
        {
            public int Id { get; init; }
            public DateTime Due { get; init; }
            public List<string> Routes { get; init; } = new();
            public Dictionary<string, string> Materials { get; init; } = new();
        }

        private static List<GreedyGroupFormationHelper.GreedyBatch<Item>> Run(
            List<Item> items,
            string[] groupable,
            int maxPerBatch = 8,
            GroupingConfig? cfg = null)
        {
            return GreedyGroupFormationHelper.FormBatches(
                items,
                dueDateOf: x => x.Due,
                routeCodesOf: x => x.Routes,
                materialKeyOf: (code, item) =>
                    item.Materials.TryGetValue(code, out var v) ? v : "",
                groupableCodes: groupable,
                maxOrdersPerBatch: maxPerBatch,
                minBatchSavingMinutes: 1.0,
                cfg: cfg);
        }

        [Fact]
        public void KhongDuHaiDon_KhongTaoBatch()
        {
            var items = new List<Item>
            {
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_A" } }
            };

            Assert.Empty(Run(items, new[] { "PHU" }));
        }

        [Fact]
        public void HaiDonCungVatTu_CungCongDoan_TaoMotBatch()
        {
            var items = new List<Item>
            {
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_A" } },
                new() { Id = 2, Due = new DateTime(2026, 1, 2), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_A" } }
            };

            var batches = Run(items, new[] { "PHU" });

            Assert.Single(batches);
            Assert.Equal(2, batches[0].Members.Count);
            Assert.Contains("PHU", batches[0].SharedProcessCodes);
            Assert.True(batches[0].SavedSetupMinutes > 0);
        }

        [Fact]
        public void HaiDonKhacVatTu_ChangeoverLonHonSetup_KhongGhep()
        {
            // PHU: setup 25, changeover 35 => ghep 2 don khac keo: 25 - 35 = -10 (khong dang)
            var items = new List<Item>
            {
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_A" } },
                new() { Id = 2, Due = new DateTime(2026, 1, 2), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_B" } }
            };

            Assert.Empty(Run(items, new[] { "PHU" }));
        }

        [Fact]
        public void NhieuCongDoanChung_LoiIchCongDon_LonHonChangeover()
        {
            var items = new List<Item>
            {
                new()
                {
                    Id = 1, Due = new DateTime(2026, 1, 1),
                    Routes = new() { "RALO", "PHU", "CAN", "BOI" },
                    Materials = new() { ["PHU"] = "K", ["CAN"] = "M", ["BOI"] = "S" }
                },
                new()
                {
                    Id = 2, Due = new DateTime(2026, 1, 2),
                    Routes = new() { "PHU", "CAN", "BOI" },
                    Materials = new() { ["PHU"] = "K", ["CAN"] = "M", ["BOI"] = "S" }
                }
            };

            var batches = Run(items, new[] { "PHU", "CAN", "BOI" });

            Assert.Single(batches);
            Assert.Equal(3, batches[0].SharedProcessCodes.Count);
            Assert.True(batches[0].SavedSetupMinutes >= 75);
        }

        [Fact]
        public void VuotGioiHanSoDon_PhaiTachThanhNhieuBatch()
        {
            var items = Enumerable.Range(1, 7).Select(i => new Item
            {
                Id = i,
                Due = new DateTime(2026, 1, 1).AddDays(i),
                Routes = new() { "PHU" },
                Materials = new() { ["PHU"] = "KEO_A" }
            }).ToList();

            var batches = Run(items, new[] { "PHU" }, maxPerBatch: 3);

            // 7 don, toi da 3/batch => 3+3+1 => 2 batch ghep duoc (1 don le khong duoc ghep)
            Assert.Equal(2, batches.Count);
            Assert.All(batches, b => Assert.True(b.Members.Count <= 3));

            // Khong duoc mat don: tong thanh vien = 6, con 1 don le
            Assert.Equal(6, batches.Sum(b => b.Members.Count));
        }

        [Fact]
        public void SapXepTheoNgayGiao_SeedLaDonSomNhat()
        {
            var items = new List<Item>
            {
                new() { Id = 2, Due = new DateTime(2026, 3, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "K" } },
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "K" } },
                new() { Id = 3, Due = new DateTime(2026, 2, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "K" } }
            };

            var batches = Run(items, new[] { "PHU" });

            Assert.Single(batches);
            Assert.Equal(1, batches[0].Members[0].Id);
        }

        [Fact]
        public void KhongCoCongDoanChung_KhongTaoBatch()
        {
            var items = new List<Item>
            {
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "K" } },
                new() { Id = 2, Due = new DateTime(2026, 1, 2), Routes = new() { "BE" }, Materials = new() { ["BE"] = "K" } }
            };

            Assert.Empty(Run(items, new[] { "PHU", "CAN", "BOI" }));
        }

        [Fact]
        public void ConfigTuDb_DuocUuTienHonHardCode()
        {
            // Setup PHU tang len 100 => 2 don khac keo van co loi: 100 - 35 = 65 > 0
            var cfg = new GroupingConfig { setup_minutes_phu = 100, changeover_minutes_phu = 35 };

            var items = new List<Item>
            {
                new() { Id = 1, Due = new DateTime(2026, 1, 1), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_A" } },
                new() { Id = 2, Due = new DateTime(2026, 1, 2), Routes = new() { "PHU" }, Materials = new() { ["PHU"] = "KEO_B" } }
            };

            var batches = Run(items, new[] { "PHU" }, cfg: cfg);

            Assert.Single(batches);
            Assert.True(batches[0].SavedSetupMinutes >= 65);
        }

        [Fact]
        public void GroupingConfig_ClampGiaTriVoLy()
        {
            var cfg = new GroupingConfig { max_orders_per_group_batch = 0 };
            Assert.Equal(2, cfg.GetSafeMaxOrdersPerBatch());

            cfg.max_orders_per_group_batch = 999;
            Assert.Equal(50, cfg.GetSafeMaxOrdersPerBatch());

            cfg.max_orders_per_group_batch = 5;
            Assert.Equal(5, cfg.GetSafeMaxOrdersPerBatch());
        }

        [Fact]
        public void GroupingConfig_TraCuuTheoCongDoan_CoFallback()
        {
            var cfg = new GroupingConfig
            {
                setup_minutes_phu = 25,
                setup_minutes_can = 30,
                setup_minutes_boi = 20,
                setup_minutes_default = 15
            };

            Assert.Equal(25, cfg.GetSetupMinutes("PHU"));
            Assert.Equal(30, cfg.GetSetupMinutes("can"));
            Assert.Equal(30, cfg.GetSetupMinutes("CAN_MANG"));
            Assert.Equal(20, cfg.GetSetupMinutes("BOI"));
            Assert.Equal(15, cfg.GetSetupMinutes("BE"));
            Assert.Equal(15, cfg.GetSetupMinutes(null));
        }
    }
}
