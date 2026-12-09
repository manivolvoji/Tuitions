using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TuitionManagement.API.Data;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

[DbContext(typeof(TuitionDbContext))]
[Migration("20261209140000_AddTeacherAttendance")]
partial class AddTeacherAttendance
{
}
