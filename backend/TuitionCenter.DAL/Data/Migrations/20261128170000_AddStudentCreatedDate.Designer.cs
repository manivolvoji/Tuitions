using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TuitionCenter.DAL.Data;

#nullable disable

namespace TuitionCenter.DAL.Data.Migrations;

[DbContext(typeof(TuitionDbContext))]
[Migration("20261128170000_AddStudentCreatedDate")]
partial class AddStudentCreatedDate
{
}
