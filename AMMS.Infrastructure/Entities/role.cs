using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace AMMS.Infrastructure.Entities;

/*
 * Bảng thật là "AMMS_DB.roles" (số nhiều). Khai báo [Table] tường minh
 * để không phụ thuộc vào tên DbSet trong AppDbContext.
 */
[Table("roles", Schema = "AMMS_DB")]
public partial class role
{
    public int role_id { get; set; }

    public string role_name { get; set; } = null!;

    public string? description { get; set; }

    public virtual ICollection<user> users { get; set; } = new List<user>();
}
