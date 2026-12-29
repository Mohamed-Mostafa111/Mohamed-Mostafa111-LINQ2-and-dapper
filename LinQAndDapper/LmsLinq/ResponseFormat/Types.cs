using System;
using System.Collections.Generic;
using System.Text;

namespace LmsLinq.ResponseFormat
{
   public record AICourses(string CourseCode, string CourseTitle, decimal CreditsHours);
   public record AICourseResponseFormate(AICourses Course, int PublishedModules);

	public record InstructorsProfileCourses(string FullName, string AcademicTitle, int NumberOfSections, int NumberOfCourses);
	public record DepartmentGradesReport(string TermName,string DepartmentName, int NumberOfGradedStudents, decimal AverageGPA);
	public record StudenteWhoOwedMoreThan15000Report(string studentCode, string FullName, int numberOfInvoices, decimal TotalOwed);
	public record TermINvoicesReport(string TermName, int NumberOfInvoices, decimal TotalBilledInvoices, decimal TotalCollectedInvoices);
	public record StudentStatusReport(string StudentNumber, string CourseCode, string Failedin, string Passedin, decimal ? PassedScore);
	public record RequeriedStudentCourses(byte? TermID, string CourseCode, string CourseTitle);
	public record busiestsectionPersonsData(string SectionCode, string PersonRole, string PersonEmail);
	public record StudentsInViolation(string StudentNumber, string EnrolledCourseCode, string PrequistedCourseCode, decimal minimumGrade);
	public record OverCapacitySections(string SectionCode, string CourseCode, decimal Caoacity, decimal Enrolled,decimal overBy);


}
