using Dapper;
using LmsDapper.ReturnedTypes;
using Microsoft.Data.SqlClient;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
namespace LmsDapper;

internal class Program
{
	private static async Task Main(string[] args)
	{
		/* DB Connection */
		var assembly = Assembly.GetExecutingAssembly();
		var resourceName = assembly
			.GetManifestResourceNames()
			.FirstOrDefault(name => name.EndsWith("appsettings.json", StringComparison.OrdinalIgnoreCase))
			?? throw new FileNotFoundException("Embedded resource 'appsettings.json' was not found.");

		await using var stream = assembly.GetManifestResourceStream(resourceName)
			?? throw new InvalidOperationException("Failed to open stream for 'appsettings.json'.");

		using var jsonDoc = await JsonDocument.ParseAsync(stream);

		var connectionString = jsonDoc.RootElement
			.GetProperty("ConnectionStrings")
			.GetProperty("Default")
			.GetString();

		if (string.IsNullOrWhiteSpace(connectionString))
			throw new InvalidOperationException("Connection string 'Default' is missing or empty.");

		await using var Connection = new SqlConnection(connectionString);

		Console.WriteLine("Connected to LocalDB successfully.");

		/*-----------------------------------------------------------------------------------------------------------*/
		//D1

		await Connection.OpenAsync();

		async Task<IEnumerable<Course>> GetCourses(int page, string? DeptName = null, string? CourseTitle = null, int? MinHours = null)
		{
			var Parameters = new DynamicParameters();
			var WhereFilter = "WHERE 1=1 ";

			if (!string.IsNullOrEmpty(DeptName))
			{
				WhereFilter += "AND D.Code= @Dept ";
				Parameters.Add("Dept", DeptName);
			}
			if (!string.IsNullOrEmpty(CourseTitle))
			{
				WhereFilter += "AND C.Title LIKE @CourseTitle ";
				Parameters.Add("CourseTitle", $"%{CourseTitle.Trim()}%");
			}
			if (MinHours != null)
			{
				WhereFilter += "AND C.CreditHours>=@MinHours ";
				Parameters.Add("MinHours", MinHours);
			}
			const int PageSize = 10;
			Parameters.Add("SKIP", (page - 1) * PageSize);
			Parameters.Add("TAKE", PageSize);

			var DB1SqlQuery = $"""
						SELECT C.Code, C.Title, C.CreditHours, D.Name AS DepartmentName
						FROM [academic].Courses C
						JOIN [academic].Departments D ON D.Id = C.DepartmentId
						{WhereFilter}
						ORDER BY C.Title
						OFFSET @SKIP ROWS FETCH NEXT @TAKE ROWS ONLY 
						""";
			return await Connection.QueryAsync<Course>(DB1SqlQuery, Parameters);

		}
		var page1 = await GetCourses(page: 1, "CS", "data", 3);
		var page2 = await GetCourses(page: 2);
		Console.WriteLine(string.Join(" | ", "Page", "Code", "Title", "Hours", "Department"));

		foreach (var r in page1)
			Console.WriteLine(string.Join(" | ", 1, r.Code, r.Title, r.CreditHours, r.DepartmentName));

		foreach (var r in page2)
			Console.WriteLine(string.Join(" | ", 2, r.Code, r.Title, r.CreditHours, r.DepartmentName));

		await Connection.CloseAsync();


		/*-----------------------------------------------------------------------------------------------------------*/
		//D2
		await Connection.OpenAsync();
		async Task ChickLogin(string email)
		{
			var DB2SqlQuery = """
							SELECT TOP 1 Id, FirstName,Status
							FROM [identity].Users
							WHERE Email = @Email
							""";
			var User = await Connection.QuerySingleOrDefaultAsync<User>(DB2SqlQuery, new { Email = email });
			if (User is null)
				Console.WriteLine("wrong e-mail or password");
			else
				Console.WriteLine($"welcome {User.FirstName}");
		}
		await ChickLogin("academic.office@northbridge.edu");
		await ChickLogin("ghost@simulation.academy .");
		await Connection.CloseAsync();

		// SingleOrDefault Because Email Is Uniqe so data retrived will be Single

		/*-----------------------------------------------------------------------------------------------------------*/
		//D3
		await Connection.OpenAsync();
		async Task Register(string runlabel)
		{
			var existingId = await Connection.QueryFirstOrDefaultAsync<int?>(
			"SELECT Id FROM [academic].Courses WHERE Code = @Code",
			new { Code = "CS999" });
			int CourseID = 0;
			if (existingId == null)
			{
				CourseID = await Connection.ExecuteScalarAsync<int>("""
						INSERT INTO [academic].Courses (Code, Title, CreditHours, DepartmentId)
						OUTPUT INSERTED.Id
						SELECT @Code, @Title, @Hours, Id
						FROM [academic].Departments
						WHERE Code = @DeptCode
						""", new
				{
					Code = "CS999",
					Title = "Cloud Security",
					Hours = 3m,
					DeptCode = "CS"
				});
				Console.WriteLine($"{runlabel} | create | created CS999, Id {CourseID}");
			}
			else
			{
				CourseID = existingId.Value;
				Console.WriteLine($"{runlabel} | create | CS999 already exists (Id {CourseID})");
			}

			string NewTitle = "Cloud Security Engineering";
			decimal Newhours = 4m;
			int rows = await Connection.ExecuteAsync("""
						UPDATE [academic].Courses
						SET Title = @Title, CreditHours = @Hours
						WHERE Id = @Id AND (Title <> @Title OR CreditHours <> @Hours)
						""", new
			{
				Id = CourseID,
				Title = NewTitle,
				Hours = Newhours
			});
			Console.WriteLine(rows == 0
			? $"{runlabel} | update | 0 rows updated: already up to date"
			: $"{runlabel} | update | {rows} row updated");

			var course = await Connection.QuerySingleAsync<Courseonly>(
				"SELECT Code, Title, CreditHours FROM academic.Courses WHERE Id = @Id",
				new { Id = CourseID });

			Console.WriteLine($"{runlabel} | verify | {course.Code} | {course.Title} | {course.CreditHours} h");
		}
		await Register("first");
		await Register("second");
		/*-----------------------------------------------------------------------------------------------------------*/
		//D3
		await Connection.OpenAsync();

		const string sql = """
							SELECT
							(SELECT COUNT(*)
							 FROM [identity].StudentProfiles AS sp
							 INNER JOIN [identity].Users AS u
							     ON sp.UserId = u.Id
							 WHERE u.IsDeleted = @IsDeletedStudent) AS Students,

							(SELECT COUNT(*)
							 FROM [delivery].Sections
							 WHERE Status = @OpenSectionStatus
							   AND TermId = (
							       SELECT TOP 1 Id
							       FROM [delivery].AcademicTerms
							       WHERE Status = @CurrentTermStatus
							       ORDER BY Id DESC
							   )) AS OpenSections,

							(SELECT COUNT(*)
							 FROM [finance].Invoices
							 WHERE Status = @UnpaidInvoiceStatus
							   AND TotalAmount - PaidAmount > 0) AS UnpaidInvoices;
							""";

		var dashboard = await Connection.QuerySingleAsync<AdminDashboard>(sql, new
		{
			IsDeletedStudent = (byte)0,
			OpenSectionStatus = (byte)1,
			CurrentTermStatus = (byte)1,
			UnpaidInvoiceStatus = (byte)1
		});

		Console.WriteLine($"ActiveStudents: {dashboard.Students} | OpenSections: {dashboard.OpenSections} | UnpaidInvoices: {dashboard.UnpaidInvoices}");
		await Connection.CloseAsync();

		/*-----------------------------------------------------------------------------------------------------------*/
		//D5
		await Connection.OpenAsync();
		var currentTermId = await Connection.QuerySingleAsync<int>(
			"SELECT TOP 1 Id FROM delivery.AcademicTerms WHERE Status = @Status ORDER BY Id DESC",
			new { Status = (byte)1 });

		var swOld = Stopwatch.StartNew();

		var sections = await Connection.QueryAsync<SectionRow>(
			"SELECT * FROM delivery.Sections WHERE TermId = @TermId",
			new { TermId = currentTermId });

		foreach (var section in sections)
		{
			var course = await Connection.QueryFirstAsync<CourseRow>(
				"SELECT * FROM academic.Courses WHERE Id = @Id",
				new { Id = section.CourseId });

			var students = await Connection.ExecuteScalarAsync<int>(
				"SELECT COUNT(*) FROM delivery.Enrollments WHERE SectionId = @Id",
				new { Id = section.Id });

			Console.WriteLine($"{section.SectionCode} | {course.Code} | {course.Title} | {students}");
		}

		swOld.Stop();
		Console.WriteLine($"old took {swOld.ElapsedMilliseconds} ms\n");

		Console.WriteLine("===========================================================================");
		Console.WriteLine("===========================================================================");
		Console.WriteLine("===========================================================================");
		var swNew = Stopwatch.StartNew();
		string FastSQLQuery = """
								SELECT 
									s.SectionCode,
									c.Code AS CourseCode,
									c.Title AS CourseTitle,
									COUNT(e.Id) AS Students
								FROM delivery.Sections s
								INNER JOIN academic.Courses c ON s.CourseId = c.Id
								LEFT JOIN delivery.Enrollments e ON s.Id = e.SectionId
								WHERE s.TermId = @TermId
								GROUP BY s.Id, s.SectionCode, c.Code, c.Title
								""";
		var SectionGroubs = await Connection.QueryAsync<SectionSummary>(FastSQLQuery, new { TermId = currentTermId });

		foreach (var s in SectionGroubs)
			Console.WriteLine($"{s.SectionCode} | {s.CourseCode} | {s.CourseTitle} | {s.Students}");

		swNew.Stop();
		Console.WriteLine($"new took {swNew.ElapsedMilliseconds} ms");
		await Connection.CloseAsync();

		/*-----------------------------------------------------------------------------------------------------------*/
		//B01
		var excelPath = Path.Combine(AppContext.BaseDirectory, "student-updates.xlsx");
		using var workbook = new ClosedXML.Excel.XLWorkbook(excelPath);
		var sheet = workbook.Worksheet("Students");

		if (Connection.State != System.Data.ConnectionState.Open)
			await Connection.OpenAsync();

		var existingList = await Connection.QueryAsync<string>(
			"SELECT StudentNumber FROM [identity].StudentProfiles WHERE StudentNumber IS NOT NULL");

		var existingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var s in existingList)
		{
			existingSet.Add(s.Trim());
		}

		var updatesByStudent = new Dictionary<string, StudentRow>(StringComparer.OrdinalIgnoreCase);

		int rowsInFile = 0;
		int invalidGpaCount = 0;
		int unknownCount = 0;
		int duplicatesRemoved = 0;

		foreach (var row in sheet.RowsUsed().Skip(1))
		{
			rowsInFile++;

			int rowNumber = row.RowNumber();
			string studentNumber = row.Cell(1).GetString().Trim();
			string gpaText = row.Cell(2).GetString().Trim();
			string phoneText = row.Cell(3).GetString().Trim();

			decimal? gpa = null;
			if (!string.IsNullOrWhiteSpace(gpaText))
			{
				if (!decimal.TryParse(gpaText, out decimal parsedGpa) || parsedGpa < 0 || parsedGpa > 4)
				{
					invalidGpaCount++;
					continue;
				}
				gpa = parsedGpa;
			}

			if (string.IsNullOrWhiteSpace(studentNumber) || !existingSet.Contains(studentNumber))
			{
				unknownCount++;
				continue;
			}

			if (updatesByStudent.ContainsKey(studentNumber))
			{
				duplicatesRemoved++;
			}

			string? phone = string.IsNullOrWhiteSpace(phoneText) ? null : phoneText;

			updatesByStudent[studentNumber] = new StudentRow(
				rowNumber,
				studentNumber,
				gpa,
				phone
			);
		}
		int updatedCount = 0;

		using var bulkTable = new System.Data.DataTable();
		bulkTable.Columns.Add("StudentNumber", typeof(string));
		bulkTable.Columns.Add("CurrentGpa", typeof(decimal));
		bulkTable.Columns.Add("EmergencyContactPhone", typeof(string));

		foreach (var item in updatesByStudent.Values)
		{
			bulkTable.Rows.Add(
				item.StudentNumber,
				(object?)item.CurrentGpa ?? DBNull.Value,
				(object?)item.EmergencyContactPhone ?? DBNull.Value);
		}

		using var tx = Connection.BeginTransaction();
		try
		{
			await Connection.ExecuteAsync(@"
										CREATE TABLE #StudentUpdates (
											StudentNumber NVARCHAR(100) NOT NULL PRIMARY KEY,
											CurrentGpa DECIMAL(5,2) NULL,
											EmergencyContactPhone NVARCHAR(50) NULL
										);", transaction: tx);

			using var bulkCopy = new Microsoft.Data.SqlClient.SqlBulkCopy(
				Connection,
				Microsoft.Data.SqlClient.SqlBulkCopyOptions.Default,
				tx)
			{
				DestinationTableName = "#StudentUpdates"
			};

			await bulkCopy.WriteToServerAsync(bulkTable);

			updatedCount = await Connection.ExecuteAsync(@"
					UPDATE s
					SET s.CurrentGpa = COALESCE(u.CurrentGpa, s.CurrentGpa),
						s.EmergencyContactPhone = u.EmergencyContactPhone
					FROM [identity].StudentProfiles AS s
					INNER JOIN #StudentUpdates AS u
						ON s.StudentNumber = u.StudentNumber;", transaction: tx);

			tx.Commit();
		}
		catch
		{
			tx.Rollback();
			throw;
		}

		int totalRejected = unknownCount + invalidGpaCount;
		int sentToDatabase = updatesByStudent.Count;

		Console.WriteLine($"Rows in file        : {rowsInFile:N0}");
		Console.WriteLine($"Rejected            : {totalRejected} ({unknownCount} unknown student number, {invalidGpaCount} invalid GPA)");
		Console.WriteLine($"Duplicates removed    : {duplicatesRemoved:N0}");
		Console.WriteLine($"Sent to database    : {sentToDatabase:N0}");
		Console.WriteLine($"Updated in database : {updatedCount:N0}");
	}
}