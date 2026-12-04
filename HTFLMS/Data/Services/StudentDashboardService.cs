using HTFLMS.Data.IServices;
using HTFLMS.Dtos;
using Microsoft.EntityFrameworkCore;

namespace HTFLMS.Data.Services
{
    public class StudentDashboardService
        : IStudentDashboardService
    {
        private readonly ApplicationDbContext context;

        public StudentDashboardService(
            ApplicationDbContext context)
        {
            this.context = context;
        }


        public async Task<StudentDashboardDto>
            GetDashboardAsync(int studentId)
        {
            var student = await context.Users
                .FirstOrDefaultAsync(x =>
                    x.Id == studentId &&
                    x.MemberType == "Student");

            if (student == null)
            {
                return new StudentDashboardDto();
            }


            var today = DateTime.UtcNow.Date;


            // =========================================
            // STUDENT ENROLLMENTS
            // =========================================

            var enrollments =
                await context.CourseEnrollments
                    .Include(x => x.Course)
                        .ThenInclude(c => c.Trainer)
                    .Where(x =>
                        x.StudentId == studentId)
                    .OrderByDescending(x =>
                        x.EnrolledAt)
                    .ToListAsync();


            var courseIds =
                enrollments
                    .Where(x =>
                        x.Course != null)
                    .Select(x =>
                        x.CourseId)
                    .Distinct()
                    .ToList();


            // =========================================
            // LATEST CERTIFICATE REQUESTS
            // =========================================

            var latestCertificateRequests =
                new Dictionary<int, string>();


            if (courseIds.Count > 0)
            {
                var certificateRequests =
                    await context.CertificateRequests
                        .AsNoTracking()
                        .Where(x =>
                            x.StudentId == studentId &&
                            courseIds.Contains(
                                x.CourseId))
                        .OrderByDescending(x =>
                            x.RequestedAt)
                        .ThenByDescending(x =>
                            x.Id)
                        .Select(x => new
                        {
                            x.CourseId,
                            x.Status
                        })
                        .ToListAsync();


                latestCertificateRequests =
                    certificateRequests
                        .GroupBy(x =>
                            x.CourseId)
                        .ToDictionary(
                            x => x.Key,
                            x => x.First().Status
                        );
            }


            // =========================================
            // GENERATED CERTIFICATES
            // =========================================

            var generatedCertificateCourseIds =
                new HashSet<int>();


            if (courseIds.Count > 0)
            {
                var generatedCourseIds =
                    await context.Certificates
                        .AsNoTracking()
                        .Where(x =>
                            x.StudentId == studentId &&
                            courseIds.Contains(
                                x.CourseId))
                        .Select(x =>
                            x.CourseId)
                        .Distinct()
                        .ToListAsync();


                generatedCertificateCourseIds =
                    generatedCourseIds
                        .ToHashSet();
            }


            // =========================================
            // ENROLLED COURSES
            // =========================================

            var enrolledCourses =
                enrollments
                    .Where(x =>
                        x.Course != null)
                    .Select(x =>
                    {
                        var course =
                            x.Course!;


                        var lifecycleStatus =
                            GetCourseLifecycleStatus(
                                course.BatchStartDate,
                                course.BatchEndDate,
                                today);


                        latestCertificateRequests
                            .TryGetValue(
                                course.Id,
                                out var certificateStatus);


                        var isCertificateGenerated =
                            generatedCertificateCourseIds
                                .Contains(
                                    course.Id);


                        var courseResult =
                            GetCourseResult(
                                lifecycleStatus,
                                certificateStatus,
                                isCertificateGenerated);


                        return new StudentEnrolledCoursesDto
                        {
                            CourseId =
                                x.CourseId,

                            Title =
                                course.Title,

                            Category =
                                course.Category,

                            TrainerName =
                                course.Trainer != null
                                    ? course.Trainer.Name
                                    : "No Trainer",

                            CourseImagePath =
                                course.CourseImagePath,

                            BatchStartDate =
                                course.BatchStartDate,

                            BatchEndDate =
                                course.BatchEndDate,

                            EnrollmentStatus =
                                x.Status,

                            LifecycleStatus =
                                lifecycleStatus,

                            CourseResult =
                                courseResult,

                            // Existing safe default.
                            ProgressPercentage = 0
                        };
                    })
                    .ToList();


            // =========================================
            // PENDING ASSIGNMENTS
            // =========================================

            var pendingAssignmentQuery = await (
                from assignment in context.Assignments

                join enrollment
                    in context.CourseEnrollments
                    on assignment.CourseId
                    equals enrollment.CourseId

                join course
                    in context.Courses
                    on assignment.CourseId
                    equals course.Id

                where
                    enrollment.StudentId == studentId

                    && enrollment.Status == "Active"

                    && assignment.IsActive

                    && (
                        course.BatchEndDate == null ||
                        course.BatchEndDate.Value.Date > today
                    )

                    && !context.AssignmentSubmissions.Any(
                        submission =>
                            submission.AssignmentId ==
                                assignment.Id
                            &&
                            submission.StudentId ==
                                studentId
                    )

                orderby assignment.DueDateTime

                select assignment
            )
            .Include(a => a.Course)
            .ToListAsync();


            var now =
                DateTime.UtcNow;


            var allPendingDeadlines =
                pendingAssignmentQuery
                    .Select(a =>
                    {
                        var isOverdue =
                            a.DueDateTime < now;


                        return new StudentUpcomingDeadlineDto
                        {
                            AssignmentId =
                                a.Id,

                            CourseId =
                                a.CourseId,

                            AssignmentTitle =
                                a.Title,

                            CourseTitle =
                                a.Course != null
                                    ? a.Course.Title
                                    : "Course",

                            DueDateTime =
                                a.DueDateTime,

                            DueText =
                                FormatDueText(
                                    a.DueDateTime,
                                    now),

                            Status =
                                isOverdue
                                    ? "Overdue"
                                    : "Pending",

                            StatusClass =
                                isOverdue
                                    ? "danger"
                                    : "pending",

                            RedirectUrl =
                                $"/Student/Courses/Details/{a.CourseId}?tab=slides-assignments&assignmentId={a.Id}"
                        };
                    })
                    .ToList();


            var dashboardDeadlines =
                allPendingDeadlines
                    .OrderByDescending(x =>
                        x.Status == "Overdue")
                    .ThenBy(x =>
                        x.DueDateTime)
                    .Take(5)
                    .ToList();


            // =========================================
            // DASHBOARD COUNTS
            // =========================================

            var activeCourseCount =
                enrolledCourses.Count(x =>
                    x.LifecycleStatus == "Upcoming" ||
                    x.LifecycleStatus == "In Progress");


            var completedCourseCount =
                enrolledCourses.Count(x =>
                    x.LifecycleStatus == "Completed");


            // =========================================
            // DASHBOARD RESULT
            // =========================================

            return new StudentDashboardDto
            {
                StudentName =
                    student.Name,

                TotalEnrolledCourses =
                    enrollments.Count,

                ActiveCourseCount =
                    activeCourseCount,

                CompletedCourseCount =
                    completedCourseCount,

                LessonsCompleted = 0,

                AverageGrade = 0,

                PendingTasks =
                    allPendingDeadlines.Count,

                EnrolledCourses =
                    enrolledCourses,

                UpcomingDeadlines =
                    dashboardDeadlines
            };
        }


        // =========================================
        // COURSE LIFECYCLE
        // =========================================

        private static string GetCourseLifecycleStatus(
            DateTime batchStartDate,
            DateTime? batchEndDate,
            DateTime today)
        {
            if (today <
                batchStartDate.Date)
            {
                return "Upcoming";
            }


            if (batchEndDate.HasValue &&
                today >=
                batchEndDate.Value.Date)
            {
                return "Completed";
            }


            return "In Progress";
        }


        // =========================================
        // COURSE RESULT
        // =========================================

        private static string GetCourseResult(
            string lifecycleStatus,
            string? certificateStatus,
            bool isCertificateGenerated)
        {
            // Result only matters once
            // the course batch has ended.
            if (!string.Equals(
                    lifecycleStatus,
                    "Completed",
                    StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }


            // Generated certificate means
            // student has passed.
            if (isCertificateGenerated)
            {
                return "Passed";
            }


            // Approved request also means
            // student has passed, even if
            // PDF is not generated yet.
            if (string.Equals(
                    certificateStatus,
                    "Approved",
                    StringComparison.OrdinalIgnoreCase))
            {
                return "Passed";
            }


            // Pending, Rejected, Not Applied,
            // or no certificate record.
            return "Incomplete";
        }


        // =========================================
        // DEADLINE TEXT
        // =========================================

        private static string FormatDueText(
            DateTime dueDateTime,
            DateTime now)
        {
            var dueDate =
                dueDateTime.Date;

            var today =
                now.Date;


            if (dueDate < today)
            {
                var overdueDays =
                    (today - dueDate).Days;


                if (overdueDays == 1)
                {
                    return "Yesterday";
                }


                return
                    $"{overdueDays} days overdue";
            }


            if (dueDate == today)
            {
                return
                    $"Today {dueDateTime:hh:mm tt}";
            }


            if (dueDate ==
                today.AddDays(1))
            {
                return
                    $"Tomorrow {dueDateTime:hh:mm tt}";
            }


            var daysLeft =
                (dueDate - today).Days;


            if (daysLeft <= 7)
            {
                return
                    $"In {daysLeft} days";
            }


            return dueDateTime
                .ToString(
                    "dd MMM, hh:mm tt");
        }
    }
}