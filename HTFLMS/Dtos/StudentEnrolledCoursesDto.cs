using System;

namespace HTFLMS.Dtos
{
    public class StudentEnrolledCoursesDto
    {
        public int CourseId { get; set; }

        public string Title { get; set; } = "";

        public string Category { get; set; } = "";

        public string? TrainerName { get; set; }

        public string? CourseImagePath { get; set; }

        public DateTime BatchStartDate { get; set; }

        public DateTime? BatchEndDate { get; set; }


        // Actual enrollment DB status:
        // Active, Dropped, Completed
        public string EnrollmentStatus { get; set; } = "";


        // Date-based lifecycle:
        // Upcoming, In Progress, Completed
        public string LifecycleStatus { get; set; } = "";


        // Only relevant after course completion:
        // Passed, Incomplete
        public string CourseResult { get; set; } = "";


        public int ProgressPercentage { get; set; } = 0;
    }
}