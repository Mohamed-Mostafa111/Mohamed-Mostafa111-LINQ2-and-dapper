using LmsLinq;
using LmsLinq.Data;
using LmsLinq.Models;
using LmsLinq.ResponseFormat;

// Pure C# (.NET 10) in-memory LMS — practice LINQ against real-shaped data.
var db = LmsDb.CreateSeeded(seed: 42);


// gpa > 2


// selectMany => allow projection
// source => studentProfile
// target => ernrollments

var names = db.DepartmentList
    .Where(d => d.Code == "CS")
    .SelectMany(d => d.Courses)
    .SelectMany(c => c.Sections)
    .Where(s => s.Term.TermCode == "2026-SPRING")
    .SelectMany(s => s.Instructors)
    .Select(t => t.Instructor.User.FirstName)
    .Distinct();
//Q1 
#region 01 COURSE DESIGNER
var AICourses = db.CourseList
    .Where(Course => Course.Code.Contains("AI") && Course.IsActive && Course.CreditHours >= 3)
    .Join(
        db.CourseModuleList.Where(module => module.IsPublished),
        course => course.Id,
        module => module.CourseId,
        (course, module) => new AICourseResponseFormate(
            new AICourses(course.Code, course.Title, course.CreditHours),
            db.CourseModuleList.Count(module => module.CourseId == course.Id && module.IsPublished)
        )
    )
    .Distinct()
    .OrderByDescending(course => course.PublishedModules)
    .ThenBy(Course => Course.Course.CourseTitle)
    .ToList();

Console.WriteLine(string.Join("\n", AICourses.Select(course =>
    $"{course.Course.CourseCode,-10} | {course.Course.CourseTitle,-38} | {course.Course.CreditsHours,2} cr | {course.PublishedModules,2} modules")));
#endregion 
/*-----------------------------------------------------------------------------------------------*/

// Q2
#region 02 INSTRUCTORS PROFILE
var InstructorsProfile = db.CourseList
    .Where(Course => Course.Code.Contains("CS"))
    .Join(
     db.SectionList.Where(Section => Section.Term.TermCode == "2026-SPRING"),
     Course => Course.Id,
     Section => Section.CourseId,
     (Course, Section) => new { Course, Section }
    )
    .SelectMany(CourseSection => CourseSection.Section.Instructors, (CourseSection, CourseSectionInstructor) =>
        new
        {
            CourseSection.Course,
            CourseSection.Section,
            CourseSectionInstructor.InstructorId
        }
    )
    .Join(
     db.InstructorList,
     CourseSectionInstructor => CourseSectionInstructor.InstructorId,
     Instructor => Instructor.Id,
     (CourseSectionInstructor, Instructor) =>
         new
         {
             CourseSectionInstructor.Course,
             CourseSectionInstructor.Section,
             Instructor.User.FirstName,
             Instructor.User.LastName,
             Instructor.AcademicTitle,
             Instructor.Id
         }
    )
    .GroupBy(x => new { x.Id, x.FirstName, x.LastName, x.AcademicTitle })
    .Select(InstructorProfile =>
    new InstructorsProfileCourses(
        $"{InstructorProfile.Key.FirstName} {InstructorProfile.Key.LastName}",
        InstructorProfile.Key.AcademicTitle,
        InstructorProfile.DistinctBy(x => x.Section.Id).Count(),
        InstructorProfile.Select(x => x.Course).DistinctBy(Course => Course.Id).Count()
    ))
    .OrderByDescending(InstructorProfile => InstructorProfile.NumberOfSections)
    .ThenBy(InstructorProfile => InstructorProfile.FullName);

Console.WriteLine(string.Join("\n", InstructorsProfile.Select(instructor =>
    $"{instructor.FullName,-30} | {instructor.AcademicTitle,-20} | {instructor.NumberOfSections,2} sections | {instructor.NumberOfCourses,2} courses")));
#endregion

/*-----------------------------------------------------------------------------------------------*/
//Q3
#region 03 QUALITY OFFICE
var DepartmentGradesReport = db.DepartmentList
    .SelectMany(Department => Department.Courses, (Department, Course) => new { Department, Course })
    .SelectMany(DepartmentCourse => DepartmentCourse.Course.Sections, (DepartmentCourse, Section) => new { DepartmentCourse.Department, Section })
    .Join(
        db.AcademicTermList,
        DepartmentSection => DepartmentSection.Section.TermId,
        Term => Term.Id,
        (DepartmentSection, Term) => new { DepartmentSection.Department, DepartmentSection.Section, Term }
    )
    .SelectMany(DepartmentSectionTerm => DepartmentSectionTerm.Section.Enrollments
                                         .Where(Enrollment => Enrollment.FinalScore != null),
                                          (DepartmentSectionTerm, Enrollment) => new
                                          {
                                              Department = DepartmentSectionTerm.Department.Code,
                                              Term = DepartmentSectionTerm.Term.Name,
                                              FinalGrade = Enrollment.FinalScore
                                          }
    )
    .GroupBy(DepartmentSectionTerm => new { DepartmentSectionTerm.Department, DepartmentSectionTerm.Term })
    .Select(DepartmentTermGroup => new DepartmentGradesReport(
        DepartmentTermGroup.Key.Term,
        DepartmentTermGroup.Key.Department,
        DepartmentTermGroup.Count(),
        Math.Round(DepartmentTermGroup.Average(x => x.FinalGrade ?? 0), 2)
    ))
    .Where(DepartmentTermGroup => DepartmentTermGroup.NumberOfGradedStudents >= 50)
    .OrderBy(DepartmentTermGroup => DepartmentTermGroup.TermName)
    .ThenByDescending(DepartmentTermGroup => DepartmentTermGroup.AverageGPA);

Console.WriteLine(string.Join("\n", DepartmentGradesReport.Select(department =>
    $"{department.TermName,-30} | {department.DepartmentName,-20} | {department.NumberOfGradedStudents,2} students | {department.AverageGPA,5:0.00} average")));
#endregion

/*-----------------------------------------------------------------------------------------------*/

//Q4
#region 04 CFO

var StudentInvoicesReport = db.UserList
    .Join(
      db.StudentList,
      User => User.Id,
      student => student.UserId,
      (User, Student) => new { User.FirstName, User.LastName, Student }
    )
    .SelectMany(StudnetUser => StudnetUser.Student.Invoices,
                            (StudentUser, Invoices) => new
                            {
                                FullName = $"{StudentUser.FirstName} {StudentUser.LastName}",
                                StudentNumber = StudentUser.Student.StudentNumber,
                                Invoice = Invoices.TotalAmount - Invoices.PaidAmount
                            }
    )
    .AggregateBy(StudentProfile => new { StudentProfile.FullName, StudentProfile.StudentNumber },
                                  (Total: 0m, Count: 0),
                                  (CurrentInv, TotalInv) => (CurrentInv.Total + TotalInv.Invoice, CurrentInv.Count + 1)
    )
    .Where(Invoice => Invoice.Value.Total > 15000)
    .Select(StudentProfileInvoices => new StudenteWhoOwedMoreThan15000Report(
                                    studentCode: StudentProfileInvoices.Key.StudentNumber,
                                    FullName: StudentProfileInvoices.Key.FullName,
                                    numberOfInvoices: StudentProfileInvoices.Value.Count,
                                    TotalOwed: StudentProfileInvoices.Value.Total)
    )
    .OrderByDescending(Student => Student.TotalOwed)
    .ThenBy(student => student.FullName)
    .ToList();

Console.WriteLine(string.Join("\n", StudentInvoicesReport.Select(Student =>
   $"{Student.studentCode,-30} | {Student.FullName,-20} | {Student.numberOfInvoices,2}  | {Student.TotalOwed,2} ")));
#endregion

/*-----------------------------------------------------------------------------------------------*/

//Q5 
#region 05 FINANCE

var InvoicesReport = db.AcademicTermList
    .LeftJoin(
      db.InvoiceList,
      AcademicTerm => AcademicTerm.Id,
      Invoice => Invoice.TermId,
      (Term, Invoice) => new { TermName = Term.Name, Invoice }
    )
    .AggregateBy(
                 TermInvoices => TermInvoices.TermName,
                 (InvoicesCount: 0, TotalBilledInvoices: 0m, TotalPaiedInvoices: 0m),
                 (CurrentState, CurrentInvoice) => CurrentInvoice.Invoice is null ?
                 CurrentState :
                 (
                   CurrentState.InvoicesCount + 1,
                   CurrentState.TotalBilledInvoices + CurrentInvoice.Invoice.TotalAmount,
                   CurrentState.TotalPaiedInvoices + CurrentInvoice.Invoice.PaidAmount)
    )
    .Select(TermInvoices => new TermINvoicesReport(
                                TermInvoices.Key,
                                TermInvoices.Value.InvoicesCount,
                                TermInvoices.Value.TotalBilledInvoices,
                                TermInvoices.Value.TotalPaiedInvoices)
    )
    .OrderBy(termInvoice => termInvoice.NumberOfInvoices)
    .ToList();

Console.WriteLine(string.Join("\n", InvoicesReport.Select(termInvoice =>
 $"{termInvoice.TermName,-30} | {termInvoice.NumberOfInvoices,-20} | {termInvoice.TotalBilledInvoices,12:N2}  | {termInvoice.TotalCollectedInvoices,12:N2} ")));
#endregion
/*-----------------------------------------------------------------------------------------------*/
//Q6

#region 06 ACADEMIC ADVISOR

var StudentsReport = db.EnrollmentList
    .Where(Enrollment => Enrollment.FinalScore != null && Enrollment.EnrollmentStatus.Name == "Failed")
    .Join(
        db.EnrollmentList.Where(Enrollment => Enrollment.FinalScore != null && Enrollment.EnrollmentStatus.Name == "Completed"),
        FailedStudent => new { FailedStudent.StudentId, FailedStudent.Section.CourseId },
        PassedStudent => new { PassedStudent.StudentId, PassedStudent.Section.CourseId },
        (Failed, Passed) => new { Failed, Passed }
    )
    .Where(attemptPair => attemptPair.Passed.Section.Term.StartDate > attemptPair.Failed.Section.Term.StartDate)
    .Join(
       db.StudentList,
       attemppair => attemppair.Failed.StudentId,
       student => student.Id,
       (attemptpair, Student) => new StudentStatusReport(
           Student.StudentNumber,
           attemptpair.Passed.Section.Course.Code,
           attemptpair.Failed.Section.Term.TermCode,
           attemptpair.Passed.Section.Term.TermCode,
           attemptpair.Passed.FinalScore
       )
    )

.OrderBy(report => report.StudentNumber)
    .ThenBy(report => report.CourseCode)
    .ToList();
Console.WriteLine(string.Join("\n", StudentsReport.Select(student =>
$"{student.StudentNumber,-30} | {student.CourseCode,-20} | {student.Failedin,-15}  | {student.Passedin,-15}  | {student.PassedScore} ")));
#endregion
/*-----------------------------------------------------------------------------------------------*/
//Q7
#region 07 ACADEMIC ADVISOR
var StudentCourses = db.CourseList
    .SelectMany(Course => Course.ProgramCourses.Where(ProgramCourse => ProgramCourse.IsRequired),
               (Course, ProgramCourse) =>
               new
               {
                   ProgramCourse.RecommendedTerm,
                   ProgramCourse.ProgramId,
                   Course.Code,
                   Course.Title,
                   Course.Id
               }
    )
    .Join(
       db.ProgramList.Where(Program => Program.IsActive),
       ProgramCourse => ProgramCourse.ProgramId,
       Course => Course.Id,
       (ProgramCourse, program) => new { program.Memberships, ProgramCourse.RecommendedTerm, ProgramCourse.Code, ProgramCourse.Title, ProgramCourse.Id }
    )
    .SelectMany(ProgramCourse => ProgramCourse.Memberships.Where(MemberShip => MemberShip.IsActive),
               (ProgramCourse, MemberShips) =>
               new
               {
                   MemberShips.StudentId,
                   ProgramCourse.RecommendedTerm,
                   ProgramCourse.Code,
                   ProgramCourse.Title,
                   ProgramCourse.Id
               }
    )
    .Join(db.StudentList.Where(student => student.StudentNumber == "S202000001"),
      ProgramCourseMembership => ProgramCourseMembership.StudentId,
      Student => Student.Id,
      (ProgramCourseMembership, Student) => new { ProgramCourseMembership, Student }
    )
    .ExceptBy(
      db.EnrollmentList
      .Where(Enrollment => Enrollment.Student.StudentNumber == "S202000001" && Enrollment.EnrollmentStatusId == 2)
      .Select(Enrollment => Enrollment.Section.CourseId),
      requiredCourse => requiredCourse.ProgramCourseMembership.Id
    )
    .Select(StudentRequriedCourses => new RequeriedStudentCourses(
        StudentRequriedCourses.ProgramCourseMembership.RecommendedTerm,
        StudentRequriedCourses.ProgramCourseMembership.Code,
        StudentRequriedCourses.ProgramCourseMembership.Title)
    )
    .OrderBy(course => course.TermID)
    .ThenBy(course => course.CourseCode)
    .ToList();
Console.WriteLine(string.Join("\n", StudentCourses.Select(Course => $"{Course.TermID,-30} | {Course.CourseCode,-20} | {Course.CourseTitle,2}")));
#endregion
/*-----------------------------------------------------------------------------------------------*/
//Q8
#region 08 REGISTRAR

var BusiestSection = db.EnrollmentList
.Where(Enrollment => Enrollment.EnrollmentStatus.Name == "Enrolled" && Enrollment.Section.Term.TermCode == "2026-SPRING")
.GroupBy(Enrollment => new { Enrollment.SectionId, Enrollment.Section.SectionCode })
.OrderByDescending(EnrollmentSection => EnrollmentSection.Count())
.ThenBy(EnrollmentSection => EnrollmentSection.Key.SectionCode)
.FirstOrDefault();

var Students = BusiestSection
    .Join(db.StudentList,
      BusiestSection => BusiestSection.StudentId,
      StudentProfile => StudentProfile.Id,
      (BusiestSection, StudentProfile) => new busiestsectionPersonsData(BusiestSection.Section.SectionCode, "Student", StudentProfile.User.Email)
    ).ToList();

var PersonsData = BusiestSection
    .SelectMany(BusiestSection => BusiestSection.Section.Instructors,
                (BusiestSection, Instructors) => new busiestsectionPersonsData(
                    BusiestSection.Section.SectionCode,
                    Instructors.Instructor.AcademicTitle,
                    Instructors.Instructor.User.Email
                )
    )
    .UnionBy(Students, Person => Person.PersonEmail)
    .ToList();
Console.WriteLine(string.Join("\n", PersonsData.Select(Person => $"{Person.SectionCode,-30} | {Person.PersonRole,-20} | {Person.PersonEmail,2}")));
#endregion
/*-----------------------------------------------------------------------------------------------*/
//Q9
#region 09 REGISTRAR

var CompeletedGrades = db.EnrollmentList
    .Where(Enrollment => Enrollment.EnrollmentStatus.Name == "Completed" && Enrollment.FinalGrade != null)
    .Select(CompeletedGrades => new
    {
        StudentNumber = CompeletedGrades.Student.StudentNumber,
        CourseId = CompeletedGrades.Section.CourseId,
        CourseCode = CompeletedGrades.Section.Course.Code,
        StudentFinalScore = CompeletedGrades.FinalScore
    })
    .ToLookup(CompeletedGradeGroub => (CompeletedGradeGroub.StudentNumber, CompeletedGradeGroub.CourseId));

var SpringEnrollments = db.EnrollmentList
    .Where(Enrollment => Enrollment.EnrollmentStatus.Name == "Enrolled" &&
           Enrollment.Section.Term.TermCode == "2026-SPRING" &&
           Enrollment.Section.Course.Department.Code == "CS")
    .Select(StudentCourseEnrollment => new
    {
        StudentNumber = StudentCourseEnrollment.Student.StudentNumber,
        CourseId = StudentCourseEnrollment.Section.CourseId,
        CourseCode = StudentCourseEnrollment.Section.Course.Code
    })
    .Join(
      db.CoursePrerequisiteList,
      SpringEnrollments => SpringEnrollments.CourseId,
      CoursePrerequisites => CoursePrerequisites.CourseId,
      (SpringEnrollments, CoursePrerequisite) => new
      {
          StudentNumber = SpringEnrollments.StudentNumber,
          EnrolledCourseCode = SpringEnrollments.CourseCode,
          PrerequisiteCourseId = CoursePrerequisite.PrerequisiteCourseId,
          PrerequisiteCourseCode = CoursePrerequisite.PrerequisiteCourse.Code,
          MinimumGrade = CoursePrerequisite.MinimumGradePercent

      }
    ).Where(student =>
    {

        var GradeRecords = CompeletedGrades[(student.StudentNumber, student.PrerequisiteCourseId)];
        return !GradeRecords.Any(GradedRecord => GradedRecord.StudentFinalScore >= student.MinimumGrade);
    })
     .Select(Student => new StudentsInViolation(Student.StudentNumber, Student.EnrolledCourseCode, Student.PrerequisiteCourseCode, Student.MinimumGrade)

     )
.OrderBy(candidate => candidate.EnrolledCourseCode)
.ThenBy(candidate => candidate.PrequistedCourseCode)
.ThenBy(candidate => candidate.StudentNumber)
.ToList();

Console.WriteLine($"{"Student Number",-15} | {"Enrolled Course",-15} | {"Missing Prerequisite",-20} | {"Minimum Grade"}");
Console.WriteLine(new string('-', 72));

var violationRows = SpringEnrollments.Select(violationRecord =>
    $"{violationRecord.StudentNumber,-15} | {violationRecord.EnrolledCourseCode,-15} | {violationRecord.PrequistedCourseCode,-20} | {violationRecord.minimumGrade}"
);

Console.WriteLine(string.Join(Environment.NewLine, violationRows));

#endregion

/*-----------------------------------------------------------------------------------------------*/
//Q10
#region 10 REGISTRAR

var Sections = db.EnrollmentList
    .Where(Enrollment => Enrollment.EnrollmentStatus.CountsTowardCapacity &&
           Enrollment.EnrollmentStatus.Name == "Enrolled" &&
           Enrollment.Section.Term.AcademicYear == 2026
    )
    .GroupBy(Enrollment => new { Enrollment.SectionId, Enrollment.Section.Course.Code, Enrollment.Section.SectionCode, Enrollment.Section.Capacity })
    .ToDictionary(GroupedSections => GroupedSections.Key.SectionId,
        GroupedSections => new OverCapacitySections(
          GroupedSections.Key.SectionCode,
          GroupedSections.Key.Code,
          GroupedSections.Key.Capacity,
          GroupedSections.Count(),
          GroupedSections.Count() - GroupedSections.Key.Capacity
        )
    )
    .OrderByDescending(Enrollment => Enrollment.Value.overBy);

Console.WriteLine(string.Join("\n", Sections
    .Where(Section => Section.Value.Enrolled - Section.Value.Caoacity > 0)
    .Select(Section => $"{Section.Value.SectionCode,-30} |" +
         $"{Section.Value.CourseCode,-20} |" +
         $"{Section.Value.Enrolled,-10} |" +
         $"{Section.Value.Caoacity,-10} |" +
         $"{Section.Value.Enrolled - Section.Value.Caoacity,-10}"
    )
));
#endregion

