using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Shared.DTOs.Common
{
    public class PagedResultLite<T>
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public bool HasNext { get; set; }
        public List<T> Data { get; set; } = new();

        /// <summary>
        /// Tổng số bản ghi. null = không đếm — FE hiện "Trang trước/Sau".
        /// Có giá trị thì FE hiện được "Trang x/y".
        /// </summary>
        public int? Total { get; set; }

        /// <summary>Tổng số trang. null khi Total null.</summary>
        public int? TotalPages { get; set; }
    }

    /// <summary>
    /// Nhóm A của pagination — luôn có tổng số.
    /// Shape: { page, pageSize, total, totalPages, data }
    /// </summary>
    public class PagedResult<T>
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }
        public int TotalPages { get; set; }
        public List<T> Data { get; set; } = new();
    }
}
