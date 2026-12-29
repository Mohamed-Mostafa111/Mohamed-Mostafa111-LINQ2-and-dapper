using System;
using System.Collections.Generic;
using System.Text;

namespace LmsDapper.ReturnedTypes
{
	public record Course(string Code, string Title, decimal CreditHours, string DepartmentName);
	public record Courseonly(string Code, string Title, decimal CreditHours);
	public record User(long Id, string FirstName, byte Status);
	public  record AdminDashboard(int Students, int OpenSections, int UnpaidInvoices);
	public  record SectionRow(
	long Id,
	int CourseId,
	int TermId,
	string SectionCode,
	short Capacity,
	string? Location,
	DateTime CreatedAtUtc,
	byte[] RowVersion,
	byte DeliveryMode,
	byte Status);

	public  record CourseRow(
    int Id,
	int DepartmentId,
	string Code,
	string Title,
	string? Description,
	decimal CreditHours,
	decimal PassingScore,
	bool IsActive,
	DateTime CreatedAtUtc,
	decimal Price);

	public record SectionSummary(string SectionCode, string CourseCode, string CourseTitle, int Students);
	public record StudentRow(
		int RowNumber,
		string StudentNumber,
		decimal? CurrentGpa,
		string? EmergencyContactPhone
	);

	public record DbStudent(
		string StudentNumber,
		decimal? CurrentGpa
	);
}
