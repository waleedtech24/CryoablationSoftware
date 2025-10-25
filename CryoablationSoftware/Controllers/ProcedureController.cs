using CryoablationSoftware.Constants;
using CryoablationSoftware.Data;
using CryoablationSoftware.Services;
using CryoablationSoftware.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SelectPdf;
using static CryoablationSoftware.ViewModel.ProcedureEditViewModel;

namespace CryoablationSoftware.Controllers
{
    [Authorize]
    public class ProcedureController : Controller
    {
        private readonly IProcedureService _procedureService;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;

        public ProcedureController(IProcedureService procedureService, UserManager<IdentityUser> userManager,   ApplicationDbContext context)
        {
            _procedureService = procedureService;
            _userManager = userManager;
            _context = context;
        }

        #region Dashboard & Main Views

        public async Task<IActionResult> Index()
        {
            var dashboardData = await _procedureService.GetDashboardDataAsync();
            return View(dashboardData);
        }

        public async Task<IActionResult> Procedures()
        {
            var procedures = await _procedureService.GetAllProceduresAsync();
            return View(procedures);
        }

        [HttpGet]
        public async Task<IActionResult> Details(Guid id)
        {
            var procedure = await _procedureService.GetProcedureDetailsAsync(id);
            if (procedure == null)
            {
                return NotFound();
            }

            return View(procedure);
        }

        #endregion

        #region Create Procedure

        [HttpGet]
        public async Task<IActionResult> Create(Guid? patientId)
        {
            await LoadCreateViewData();

            var model = new ProcedureCreateViewModel();

            // Set default date to tomorrow at 9 AM if not specified
            model.ProcedureDate = DateTime.Now.Date.AddDays(1).AddHours(9);
            model.ProcedureStatus = "Scheduled"; // Set default status

            if (patientId.HasValue)
            {
                model.PatientId = patientId.Value;
                // Load patient name for display
                var patients = await _procedureService.GetActivePatientsAsync();
                var patient = patients.FirstOrDefault(p => p.PatientId == patientId.Value);
                model.PatientName = patient?.PatientName;
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProcedureCreateViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userId = _userManager.GetUserId(User);
                var result = await _procedureService.CreateProcedureAsync(model, userId);

                if (result)
                {
                    TempData["SuccessMessage"] = "Procedure created successfully";
                    return RedirectToAction(nameof(Procedures));
                }
                else
                {
                    TempData["ErrorMessage"] = "Error creating procedure. Please check item availability.";
                }
            }
            else
            {
                // Add detailed error messages
                TempData["ErrorMessage"] = "Please correct the errors below and try again.";
            }

            // IMPORTANT: Reload ViewBag data when returning to view with errors
            await LoadCreateViewData();

            // Ensure patient name is loaded for display even on error
            if (model.PatientId != Guid.Empty)
            {
                var patients = await _procedureService.GetActivePatientsAsync();
                var patient = patients.FirstOrDefault(p => p.PatientId == model.PatientId);
                model.PatientName = patient?.PatientName;
            }

            return View(model);
        }
        #endregion

        #region Edit Procedure

        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var procedure = await _procedureService.GetProcedureForEditAsync(id);
            if (procedure == null)
            {
                return NotFound();
            }

            var model = new ProcedureEditViewModel
            {
                ProcedureId = procedure.ProcedureId,
                PatientId = procedure.PatientId,
                PatientName = procedure.Patient?.PatientName,
                ProcedureDate = procedure.ProcedureDate,
                ProcedureROI = procedure.ProcedureROI,
                ProcedureDuration = procedure.ProcedureDuration,
                ProcedureEquipmentUsed = procedure.ProcedureEquipmentUsed,
                ProcedureRemarks = procedure.ProcedureRemarks,
                ProcedureStatus = procedure.ProcedureStatus,
                ProcedureNextDate = procedure.ProcedureNextDate,
                PreviousProcedureId = procedure.PreviousProcedureId,
                IsActive = procedure.IsActive,

                // Medical Record Data
                MedicalRecordCancerType = !string.IsNullOrEmpty(procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordCancerType)
                    ? procedure.Patient.MedicalRecords.FirstOrDefault().MedicalRecordCancerType.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()
                    : new List<string>(),
                MedicalRecordCancerStage = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordCancerStage,
                MedicalRecordComorbidities = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordComorbidities,
                MedicalRecordTumorLocation = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordTumorLocation,
                MedicalRecordAllergies = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordAllergies,
                MedicalRecordClinicalHistory = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.MedicalRecordClinicalHistory,

                // Board Approval Data
                BoardApprovalDate = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.BoardApproval?.BoardApprovalDate,
                BoardApprovalDecision = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.BoardApproval?.BoardApprovalDecision,
                BoardApprovalLetterNumber = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.BoardApproval?.BoardApprovalLetterNumber,
                BoardApprovalAttachmentPath = procedure.Patient?.MedicalRecords?.FirstOrDefault()?.BoardApproval?.BoardApprovalAttachmentPath,

                // Clinical Reports Data
                ClinicalReports = procedure.ClinicalReports?.Where(cr => cr.IsActive)?.Select(cr => new ClinicalReportEditViewModel
                {
                    ReportType = cr.ClinicalReport.ReportType,
                    ExistingFilePath = cr.ClinicalReport.ReportFilePath
                }).ToList() ?? new List<ClinicalReportEditViewModel>()
            };

            await LoadEditViewData();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ProcedureEditViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userId = _userManager.GetUserId(User);
                var result = await _procedureService.UpdateProcedureAsync(model, userId);

                if (result)
                {
                    TempData["SuccessMessage"] = "Procedure updated successfully";
                    return RedirectToAction(nameof(Details), new { id = model.ProcedureId });
                }
                else
                {
                    TempData["ErrorMessage"] = "Error updating procedure. Please try again.";
                }
            }
            else
            {
                TempData["ErrorMessage"] = "Please correct the errors below and try again.";
            }

            await LoadEditViewData();
            return View(model);
        }

        #endregion

        #region Delete Procedure

        [HttpPost]
        public async Task<IActionResult> Delete(Guid id)
        {
            var result = await _procedureService.DeleteProcedureAsync(id);

            if (result)
            {
                TempData["SuccessMessage"] = "Procedure deleted successfully";
            }
            else
            {
                TempData["ErrorMessage"] = "Error deleting procedure";
            }

            return RedirectToAction(nameof(Procedures));
        }

        #endregion

        #region Item Assignment

        [HttpGet]
        public async Task<IActionResult> AssignItems(Guid id)
        {
            var procedure = await _procedureService.GetProcedureByIdAsync(id);
            if (procedure == null)
            {
                return NotFound();
            }

            var items = await _procedureService.GetAvailableItemsAsync();
            ViewBag.AvailableItems = items.Select(i => new {
                Value = i.ItemId,
                Text = $"{i.ItemName} ({i.ItemCode})",
                Unit = i.Unit
            }).ToList();

            ViewBag.ProcedureId = id;
            ViewBag.PatientName = procedure.Patient?.PatientName;
            ViewBag.ProcedureROI = procedure.ProcedureROI;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignItem(Guid procedureId, Guid itemId, int quantity, string reason, string? notes)
        {
            var userId = _userManager.GetUserId(User);
            var result = await _procedureService.AssignItemToProcedureAsync(procedureId, itemId, quantity, reason, notes, userId);

            if (result)
            {
                TempData["SuccessMessage"] = "Item assigned successfully";
            }
            else
            {
                TempData["ErrorMessage"] = "Error assigning item";
            }

            return RedirectToAction(nameof(Details), new { id = procedureId });
        }

        [HttpPost]
        public async Task<IActionResult> RemoveAssignment(Guid assignmentId, Guid procedureId)
        {
            var result = await _procedureService.RemoveItemAssignmentAsync(assignmentId);

            if (result)
            {
                TempData["SuccessMessage"] = "Item assignment removed successfully";
            }
            else
            {
                TempData["ErrorMessage"] = "Cannot remove assignment - items may have been used";
            }

            return RedirectToAction(nameof(Details), new { id = procedureId });
        }

        #endregion

        #region Item Usage

        [HttpGet]
        public async Task<IActionResult> RecordUsage(Guid procedureId, Guid? itemId)
        {
            var procedure = await _procedureService.GetProcedureByIdAsync(procedureId);
            if (procedure == null)
            {
                return NotFound();
            }

            var itemSummaries = await _procedureService.GetProcedureItemSummaryAsync(procedureId);

            var model = new ProcedureItemUsageViewModel
            {
                ProcedureId = procedureId,
                PatientName = procedure.Patient?.PatientName,
                ProcedureROI = procedure.ProcedureROI,
                ProcedureDate = procedure.ProcedureDate
            };

            if (itemId.HasValue)
            {
                // FIXED: Changed 'is' to 'item' in lambda expression
                var itemSummary = itemSummaries.FirstOrDefault(item => item.ItemId == itemId.Value);
                if (itemSummary != null)
                {
                    model.ItemId = itemId.Value;
                    model.ItemName = itemSummary.ItemName;
                    model.ItemCode = itemSummary.ItemCode;
                    model.Unit = itemSummary.Unit;
                    model.QuantityAssigned = itemSummary.QuantityAssigned;
                    model.PreviouslyUsed = itemSummary.QuantityUsed;
                }
            }

            // FIXED: Changed 'is' to 'item' in lambda expressions
            ViewBag.AssignedItems = itemSummaries.Where(item => item.RemainingQuantity > 0).Select(item => new {
                Value = item.ItemId,
                Text = $"{item.ItemName} ({item.ItemCode}) - Remaining: {item.RemainingQuantity} {item.Unit}",
                QuantityAssigned = item.QuantityAssigned,
                PreviouslyUsed = item.QuantityUsed,
                Unit = item.Unit,
                ItemName = item.ItemName,
                ItemCode = item.ItemCode
            }).ToList();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecordUsage(ProcedureItemUsageViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userId = _userManager.GetUserId(User);
                var result = await _procedureService.RecordItemUsageAsync(model, userId);

                if (result)
                {
                    TempData["SuccessMessage"] = "Item usage recorded successfully";
                    return RedirectToAction(nameof(Details), new { id = model.ProcedureId });
                }
                else
                {
                    TempData["ErrorMessage"] = "Error recording usage - check stock availability or assignment limits";
                }
            }

            // Reload view data if validation fails
            var procedure = await _procedureService.GetProcedureByIdAsync(model.ProcedureId);
            var itemSummaries = await _procedureService.GetProcedureItemSummaryAsync(model.ProcedureId);

            model.PatientName = procedure?.Patient?.PatientName;
            model.ProcedureROI = procedure?.ProcedureROI;
            model.ProcedureDate = procedure?.ProcedureDate ?? DateTime.MinValue;

            // FIXED: Changed 'is' to 'item' in lambda expressions
            ViewBag.AssignedItems = itemSummaries.Where(item => item.RemainingQuantity > 0).Select(item => new {
                Value = item.ItemId,
                Text = $"{item.ItemName} ({item.ItemCode}) - Remaining: {item.RemainingQuantity} {item.Unit}",
                QuantityAssigned = item.QuantityAssigned,
                PreviouslyUsed = item.QuantityUsed,
                Unit = item.Unit,
                ItemName = item.ItemName,
                ItemCode = item.ItemCode
            }).ToList();

            return View(model);
        }

        #endregion

        #region Clinical Reports

        [HttpGet]
        public async Task<IActionResult> LinkReport(Guid procedureId)
        {
            var procedure = await _procedureService.GetProcedureByIdAsync(procedureId);
            if (procedure == null)
            {
                return NotFound();
            }

            var availableReports = await _procedureService.GetAvailableClinicalReportsAsync(procedure.PatientId, procedureId);

            var model = new AddClinicalReportViewModel
            {
                ProcedureId = procedureId,
                PatientName = procedure.Patient?.PatientName,
                ProcedureROI = procedure.ProcedureROI,
                ProcedureDate = procedure.ProcedureDate,
                AvailableReports = availableReports
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkReport(AddClinicalReportViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userId = _userManager.GetUserId(User);
                var result = await _procedureService.LinkClinicalReportAsync(model.ProcedureId, model.ClinicalReportId, userId);

                if (result)
                {
                    TempData["SuccessMessage"] = "Clinical report linked successfully";
                    return RedirectToAction(nameof(Details), new { id = model.ProcedureId });
                }
                else
                {
                    TempData["ErrorMessage"] = "Error linking report - may already be linked";
                }
            }

            // Reload available reports
            var procedure = await _procedureService.GetProcedureByIdAsync(model.ProcedureId);
            if (procedure != null)
            {
                model.AvailableReports = await _procedureService.GetAvailableClinicalReportsAsync(procedure.PatientId, model.ProcedureId);
            }

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> UnlinkReport(Guid procedureId, Guid clinicalReportId)
        {
            var result = await _procedureService.UnlinkClinicalReportAsync(procedureId, clinicalReportId);

            if (result)
            {
                TempData["SuccessMessage"] = "Clinical report unlinked successfully";
            }
            else
            {
                TempData["ErrorMessage"] = "Error unlinking report";
            }

            return RedirectToAction(nameof(Details), new { id = procedureId });
        }

        #endregion

        #region Filter Views

        public async Task<IActionResult> ByPatient(Guid patientId)
        {
            var procedures = await _procedureService.GetProceduresByPatientAsync(patientId);

            var patients = await _procedureService.GetActivePatientsAsync();
            var patient = patients.FirstOrDefault(p => p.PatientId == patientId);
            ViewBag.PatientName = patient?.PatientName;
            ViewBag.PatientId = patientId;

            return View("ProceduresByFilter", procedures);
        }

        public async Task<IActionResult> ByStatus(string status)
        {
            var procedures = await _procedureService.GetProceduresByStatusAsync(status);
            ViewBag.FilterTitle = $"Procedures - {status}";
            ViewBag.FilterValue = status;

            return View("ProceduresByFilter", procedures);
        }

        #endregion

        #region Generate PDF Report - SelectPdf .NET Core
        [HttpGet]
        public async Task<IActionResult> GenerateReport(Guid id)
        {
            try
            {
                var procedureDetails = await _procedureService.GetProcedureDetailsAsync(id);
                if (procedureDetails == null)
                {
                    TempData["ErrorMessage"] = "Procedure not found.";
                    return RedirectToAction("Procedures");
                }

                // Generate HTML content
                var htmlContent = GenerateHtmlReport(procedureDetails);

                if (htmlContent == null || htmlContent.Length == 0)
                {
                    TempData["ErrorMessage"] = "erroer.";
                    return RedirectToAction("Details", new { id });
                }
                // Convert HTML to PDF using SelectPdf
                var pdfBytes = ConvertHtmlToPdf(htmlContent);


                if (pdfBytes == null || pdfBytes.Length == 0)
                {
                    TempData["ErrorMessage"] = "Error generating PDF. Please try again.";
                    return RedirectToAction("Details", new { id });
                }

                var fileName = $"Procedure_Report_{SanitizeFileName(procedureDetails.PatientName)}_{procedureDetails.ProcedureDate:yyyyMMdd}.pdf";

                Response.Headers.Add("Content-Disposition", $"attachment; filename=\"{fileName}\"");
                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error generating PDF: {ex.Message}";
                return RedirectToAction("Details", new { id });
            }
        }


        private byte[] ConvertHtmlToPdf(string htmlContent)
        {
            try
            {
                // Create HTML to PDF converter instance
                var converter = new HtmlToPdf();

                converter.Options.UseHttpStreams = true;
                converter.Options.NoExternalProcesses = true;

                // Set converter options
                converter.Options.PdfPageSize = PdfPageSize.A4;
                converter.Options.PdfPageOrientation = PdfPageOrientation.Portrait;
                converter.Options.WebPageWidth = 1024;
                converter.Options.WebPageHeight = 0; // Auto height

                // Set margins (in points)
                converter.Options.MarginTop = 20;
                converter.Options.MarginBottom = 20;
                converter.Options.MarginLeft = 20;
                converter.Options.MarginRight = 20;

                // Additional rendering options
                converter.Options.JavaScriptEnabled = false;
                converter.Options.EmbedFonts = true;
                converter.Options.KeepImagesTogether = true;
                converter.Options.AutoFitWidth = HtmlToPdfPageFitMode.ShrinkOnly;

                // Enable CSS media type for print
                converter.Options.CssMediaType = HtmlToPdfCssMediaType.Print;

                // Convert HTML string to PDF document
                var pdfDocument = converter.ConvertHtmlString(htmlContent);

                // Save PDF to byte array
                var pdfBytes = pdfDocument.Save();

                // Close the PDF document
                pdfDocument.Close();

                return pdfBytes;
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage2"] = ex.Message;
                // Log the error if you have a logger
                Console.WriteLine($"Error converting HTML to PDF: {ex.Message}");
                //_logger.LogError(ex, "Error converting HTML to PDF");
                return null;
            }

        }

        private string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return "Unknown";

            // Remove invalid characters
            string invalid = new string(Path.GetInvalidFileNameChars()) + new string(Path.GetInvalidPathChars());
            foreach (char c in invalid)
            {
                fileName = fileName.Replace(c.ToString(), "");
            }

            return fileName.Trim();
        }

        private string GenerateHtmlReport(ProcedureDetailsViewModel model)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>Procedure Report - {model.PatientName}</title>
    <style>
        body {{ 
            font-family: Arial, sans-serif; 
            margin: 0;
            padding: 20px;
            color: #333; 
            line-height: 1.6;
            font-size: 12px;
        }}
        
        .header {{ 
            text-align: center; 
            border-bottom: 3px solid #0d6efd; 
            padding-bottom: 20px; 
            margin-bottom: 30px;
        }}
        
        .logo {{ 
            font-size: 24px; 
            font-weight: bold; 
            color: #0d6efd; 
            margin-bottom: 10px;
        }}
        
        .report-title {{ 
            font-size: 20px; 
            margin: 10px 0;
            color: #333;
            font-weight: bold;
        }}
        
        .section {{ 
            margin: 25px 0; 
            page-break-inside: avoid;
        }}
        
        .section-title {{ 
            font-size: 14px; 
            font-weight: bold; 
            color: #0d6efd; 
            margin-bottom: 15px;
            padding: 8px 12px;
            background: #f8f9fa;
            border-left: 4px solid #0d6efd;
        }}
        
        .info-table {{ 
            width: 100%; 
            margin: 15px 0;
        }}
        
        .info-row {{ 
            margin: 8px 0;
        }}
        
        .info-label {{ 
            font-weight: bold; 
            color: #555;
            display: inline-block;
            min-width: 140px;
        }}
        
        .status {{ 
            padding: 4px 8px; 
            border-radius: 12px; 
            font-size: 10px; 
            font-weight: bold;
        }}
        
        .status-completed {{ 
            background: #d4edda; 
            color: #155724; 
        }}
        
        .status-scheduled {{ 
            background: #fff3cd; 
            color: #856404; 
        }}
        
        .status-inprogress {{ 
            background: #d1ecf1; 
            color: #0c5460; 
        }}
        
        .status-cancelled {{ 
            background: #f8d7da; 
            color: #721c24; 
        }}
        
        table {{ 
            width: 100%; 
            border-collapse: collapse; 
            margin: 15px 0;
            font-size: 11px;
        }}
        
        th, td {{ 
            border: 1px solid #ddd; 
            padding: 8px; 
            text-align: left;
        }}
        
        th {{ 
            background-color: #f8f9fa; 
            font-weight: bold;
        }}
        
        tr:nth-child(even) {{
            background-color: #f9f9f9;
        }}
        
        .medical-record {{ 
            background: #f8f9fa; 
            padding: 15px; 
            border-radius: 6px; 
            margin: 10px 0;
        }}
        
        .cancer-type {{ 
            display: inline-block;
            background: #0d6efd; 
            color: white; 
            padding: 3px 8px; 
            border-radius: 10px; 
            font-size: 10px;
            margin: 2px 4px 2px 0;
        }}
        
        .alert {{ 
            padding: 12px; 
            border-radius: 4px; 
            margin: 10px 0;
        }}
        
        .alert-warning {{ 
            background: #fff3cd; 
            color: #856404;
            border-left: 4px solid #ffc107;
        }}
        
        .board-approval {{ 
            text-align: center; 
            padding: 20px; 
            margin: 20px 0;
            background: #f8f9fa;
            border-radius: 8px;
        }}
        
        .approval-status {{
            font-size: 18px; 
            font-weight: bold; 
            margin-bottom: 10px;
        }}
        
        .approved {{ 
            color: #198754; 
        }}
        
        .not-approved {{ 
            color: #dc3545; 
        }}
        
        .pending {{ 
            color: #ffc107; 
        }}
        
        .footer {{ 
            text-align: center; 
            margin-top: 40px; 
            padding-top: 20px; 
            border-top: 2px solid #dee2e6; 
            font-size: 10px; 
            color: #666;
        }}
        
        .two-column {{
            width: 100%;
        }}
        
        .two-column td {{
            width: 50%;
            vertical-align: top;
            padding-right: 15px;
        }}
    </style>
</head>
<body>
    <!-- Header -->
    <div class='header'>
        <div class='logo'>🏥 CryoablationSoftware</div>
        <div class='report-title'>MEDICAL PROCEDURE REPORT</div>
        <div>Generated on {DateTime.Now:dd/MM/yyyy HH:mm}</div>
    </div>

    <!-- Patient Information -->
    <div class='section'>
        <div class='section-title'>PATIENT INFORMATION</div>
        <table class='two-column'>
            <tr>
                <td>
                    <div class='info-row'>
                        <span class='info-label'>Patient Name:</span> {model.PatientName}
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>MR Number:</span> {model.PatientMRNumber}
                    </div>
                </td>
                <td>
                    <div class='info-row'>
                        <span class='info-label'>Report Date:</span> {DateTime.Now:dd/MM/yyyy}
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>Report ID:</span> {model.ProcedureId.ToString().Substring(0, 8)}...
                    </div>
                </td>
            </tr>
        </table>
    </div>

    <!-- Procedure Information -->
    <div class='section'>
        <div class='section-title'>PROCEDURE INFORMATION</div>
        <table class='two-column'>
            <tr>
                <td>
                    <div class='info-row'>
                        <span class='info-label'>Procedure Date:</span> {model.ProcedureDate:dd/MM/yyyy HH:mm}
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>Region of Interest:</span> {model.ProcedureROI}
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>Duration:</span> {model.ProcedureDuration}
                    </div>
                </td>
                <td>
                    <div class='info-row'>
                        <span class='info-label'>Status:</span> 
                        <span class='status status-{model.ProcedureStatus.ToLower().Replace("-", "")}'>{model.ProcedureStatus}</span>
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>Equipment Used:</span> {model.ProcedureEquipmentUsed ?? "Not specified"}
                    </div>
                    <div class='info-row'>
                        <span class='info-label'>Created by:</span> {model.CreatedByName}
                    </div>
                </td>
            </tr>
        </table>
        
        {(!string.IsNullOrEmpty(model.ProcedureRemarks) ? $@"
        <div class='info-row'>
            <span class='info-label'>Procedure Notes:</span><br>
            <div style='margin-top: 8px; padding: 10px; background: #f8f9fa; border-radius: 4px;'>
                {model.ProcedureRemarks}
            </div>
        </div>" : "")}
    </div>";

            // Medical Record Section
            if (model.HasMedicalRecord)
            {
                html += $@"
    <div class='section'>
        <div class='section-title'>MEDICAL RECORD</div>
        <div class='medical-record'>";

                if (model.MedicalRecordCancerType?.Any() == true)
                {
                    html += $@"
            <div class='info-row'>
                <span class='info-label'>Cancer Types:</span><br>
                {string.Join("", model.MedicalRecordCancerType.Select(ct => $"<span class='cancer-type'>{ct}</span>"))}
            </div>";
                }

                html += "<table class='two-column'><tr><td>";

                if (!string.IsNullOrEmpty(model.MedicalRecordCancerStage))
                {
                    html += $"<div class='info-row'><span class='info-label'>Cancer Stage:</span> {model.MedicalRecordCancerStage}</div>";
                }
                if (!string.IsNullOrEmpty(model.MedicalRecordTumorLocation))
                {
                    html += $"<div class='info-row'><span class='info-label'>Tumor Location:</span> {model.MedicalRecordTumorLocation}</div>";
                }

                html += "</td><td>";

                if (!string.IsNullOrEmpty(model.MedicalRecordComorbidities))
                {
                    html += $"<div class='info-row'><span class='info-label'>Comorbidities:</span> {model.MedicalRecordComorbidities}</div>";
                }

                html += "</td></tr></table>";

                if (!string.IsNullOrEmpty(model.MedicalRecordAllergies))
                {
                    html += $@"<div class='alert alert-warning'>
                <strong>⚠️ ALLERGIES:</strong> {model.MedicalRecordAllergies}
            </div>";
                }

                if (!string.IsNullOrEmpty(model.MedicalRecordClinicalHistory))
                {
                    html += $@"<div class='info-row'>
                <span class='info-label'>Clinical History:</span><br>
                <div style='margin-top: 8px; padding: 10px; background: white; border-radius: 4px;'>
                    {model.MedicalRecordClinicalHistory}
                </div>
            </div>";
                }

                html += "</div></div>";
            }

            // Board Approval Section
            if (model.HasBoardApproval)
            {
                html += $@"
    <div class='section'>
        <div class='section-title'>BOARD APPROVAL</div>
        <div class='board-approval'>
            <div class='approval-status {(model.BoardApprovalDecision == true ? "approved" : model.BoardApprovalDecision == false ? "not-approved" : "pending")}'>
                {(model.BoardApprovalDecision == true ? "✅ APPROVED" : model.BoardApprovalDecision == false ? "❌ NOT APPROVED" : "⏳ PENDING")}
            </div>";

                if (model.BoardApprovalDate.HasValue || !string.IsNullOrEmpty(model.BoardApprovalLetterNumber))
                {
                    html += "<table class='two-column'><tr>";
                    if (model.BoardApprovalDate.HasValue)
                    {
                        html += $"<td><div class='info-row'><span class='info-label'>Approval Date:</span> {model.BoardApprovalDate.Value:dd/MM/yyyy}</div></td>";
                    }
                    if (!string.IsNullOrEmpty(model.BoardApprovalLetterNumber))
                    {
                        html += $"<td><div class='info-row'><span class='info-label'>Letter Number:</span> {model.BoardApprovalLetterNumber}</div></td>";
                    }
                    html += "</tr></table>";
                }

                html += "</div></div>";
            }

            // Items Section
            if (model.ItemSummaries?.Any() == true)
            {
                html += $@"
    <div class='section'>
        <div class='section-title'>ITEMS USED</div>
        <table>
            <thead>
                <tr>
                    <th>Item Name</th>
                    <th>Code</th>
                    <th>Assigned</th>
                    <th>Used</th>
                    <th>Remaining</th>
                    <th>Status</th>
                </tr>
            </thead>
            <tbody>
                {string.Join("", model.ItemSummaries.Select(item => $@"
                <tr>
                    <td><strong>{item.ItemName}</strong></td>
                    <td>{item.ItemCode}</td>
                    <td>{item.QuantityAssigned} {item.Unit}</td>
                    <td>{item.QuantityUsed} {item.Unit}</td>
                    <td>{item.RemainingQuantity} {item.Unit}</td>
                    <td>{item.Status}</td>
                </tr>"))}
            </tbody>
        </table>
        
        <table class='two-column'>
            <tr>
                <td style='text-align: center;'>
                    <strong>Total Assigned: {model.ItemSummaries.Sum(i => i.QuantityAssigned)}</strong>
                </td>
                <td style='text-align: center;'>
                    <strong>Total Used: {model.ItemSummaries.Sum(i => i.QuantityUsed)}</strong>
                </td>
            </tr>
        </table>
    </div>";
            }

            // Clinical Reports Section
            if (model.ClinicalReports?.Any() == true)
            {
                html += $@"
    <div class='section'>
        <div class='section-title'>CLINICAL REPORTS</div>
        <table>
            <thead>
                <tr>
                    <th>Report Type</th>
                    <th>Report Date</th>
                    <th>Linked By</th>
                    <th>Linked Date</th>
                </tr>
            </thead>
            <tbody>
                {string.Join("", model.ClinicalReports.Select(report => $@"
                <tr>
                    <td><strong>{report.ReportType}</strong></td>
                    <td>{report.ReportDate:dd/MM/yyyy}</td>
                    <td>{report.LinkedByName}</td>
                    <td>{report.LinkedAt:dd/MM/yyyy}</td>
                </tr>"))}
            </tbody>
        </table>
    </div>";
            }

            html += $@"
    <div class='footer'>
        <div><strong>© {DateTime.Now.Year} CryoablationSoftware - Hospital Management System</strong></div>
        <div>This is a computer-generated report. No signature required.</div>
        <div style='margin-top: 10px;'>
            Report Generated: {DateTime.Now:dd/MM/yyyy HH:mm:ss}
        </div>
    </div>
</body>
</html>";

            return html;
        }


        #endregion



        #region By Patient - View Patient's All Procedures
        [HttpGet]
        public async Task<IActionResult> ByPatients(Guid patientId)
        {
            // Get patient details
            var patient = await _context.Patients.FindAsync(patientId);
            if (patient == null)
            {
                TempData["ErrorMessage"] = "Patient not found.";
                return RedirectToAction("Procedures");
            }

            // Get all procedures for this patient
            var procedures = await _context.Procedures
                .Where(p => p.PatientId == patientId && p.IsActive)
                .Include(p => p.CreatedBy)
                .Include(p => p.ItemAssignments.Where(ia => ia.IsActive))
                    .ThenInclude(ia => ia.Item)
                .Include(p => p.ItemUsages.Where(iu => iu.IsActive))
                .OrderByDescending(p => p.ProcedureDate)
                .Select(p => new ProcedureListViewModel
                {
                    ProcedureId = p.ProcedureId,
                    PatientName = patient.PatientName,
                    PatientMRNumber = patient.PatientMRNumber,
                    ProcedureDate = p.ProcedureDate,
                    ProcedureROI = p.ProcedureROI,
                    ProcedureDuration = p.ProcedureDuration,
                    ProcedureStatus = p.ProcedureStatus,
                    CreatedByName = p.CreatedBy.UserName ?? "Unknown",
                    CreatedAt = p.CreatedAt,
                    ItemsAssigned = p.ItemAssignments.Sum(ia => ia.QuantityAssigned),
                    ItemsUsed = p.ItemUsages.Sum(iu => iu.QuantityUsed)
                })
                .ToListAsync();

            var model = new PatientProceduresViewModel
            {
                PatientId = patientId,
                PatientName = patient.PatientName,
                PatientMRNumber = patient.PatientMRNumber,
                PatientPhone = patient.PatientPhone,
                PatientAge = patient.PatientAge,
                PatientGender = patient.PatientGender,
                Procedures = procedures
            };

            return View(model);
        }
        #endregion

        #region AJAX Methods

        [HttpGet]
        public async Task<JsonResult> GetItemStock(Guid itemId)
        {
            var stock = await _procedureService.GetAvailableStockAsync(itemId);
            return Json(new { stock = stock });
        }

        [HttpGet]
        public async Task<JsonResult> GetPatientDetails(Guid patientId)
        {
            try
            {
                var patients = await _procedureService.GetActivePatientsAsync();
                var patient = patients.FirstOrDefault(p => p.PatientId == patientId);

                if (patient != null)
                {
                    return Json(new
                    {
                        patientName = patient.PatientName,
                        mrNumber = patient.PatientMRNumber,
                        phone = patient.PatientPhone,
                        age = patient.PatientAge,
                        gender = patient.PatientGender
                    });
                }

                return Json(new { error = "Patient not found" });
            }
            catch (Exception ex)
            {
                return Json(new { error = "Error loading patient details" });
            }
        }


        [HttpGet]
        public async Task<JsonResult> GetItemAssignmentInfo(Guid procedureId, Guid itemId)
        {
            var itemSummaries = await _procedureService.GetProcedureItemSummaryAsync(procedureId);
            // FIXED: Changed 'is' to 'item' in lambda expression
            var itemSummary = itemSummaries.FirstOrDefault(item => item.ItemId == itemId);

            if (itemSummary != null)
            {
                return Json(new
                {
                    itemName = itemSummary.ItemName,
                    itemCode = itemSummary.ItemCode,
                    unit = itemSummary.Unit,
                    quantityAssigned = itemSummary.QuantityAssigned,
                    quantityUsed = itemSummary.QuantityUsed,
                    remainingQuantity = itemSummary.RemainingQuantity
                });
            }

            return Json(new { error = "Item not found" });
        }

        #endregion

        #region Private Helper Methods

        private async Task LoadCreateViewData()
        {
            try
            {
                var patients = await _procedureService.GetActivePatientsAsync();
                var items = await _procedureService.GetAvailableItemsAsync();

                ViewBag.Patients = patients.Select(p => new {
                    Value = p.PatientId,
                    Text = $"{p.PatientName} ({p.PatientMRNumber})"
                }).ToList();

                ViewBag.Items = items.Select(i => new {
                    Value = i.ItemId,
                    Text = $"{i.ItemName} ({i.ItemCode})",
                    Unit = i.Unit
                }).ToList();

                ViewBag.ProcedureStatuses = new List<string> { "Scheduled", "In-Progress", "Completed", "Cancelled" };
            }
            catch (Exception ex)
            {
                // Log error and provide empty lists to prevent view errors
                ViewBag.Patients = new List<dynamic>();
                ViewBag.Items = new List<dynamic>();
                ViewBag.ProcedureStatuses = new List<string> { "Scheduled" };

                TempData["ErrorMessage"] = "Error loading form data. Please try again.";
            }
        }

        //private async Task LoadEditViewData()
        //{
        //    var patients = await _procedureService.GetActivePatientsAsync();

        //    ViewBag.Patients = patients.Select(p => new {
        //        Value = p.PatientId,
        //        Text = $"{p.PatientName} ({p.PatientMRNumber})"
        //    }).ToList();

        //    ViewBag.ProcedureStatuses = ProcedureStatus.GetAllStatuses();
        //}

        private async Task LoadEditViewData()
        {
            ViewBag.ProcedureStatuses = new List<string> { "Scheduled", "In-Progress", "Completed", "Cancelled" };
        }

        #endregion




        #region Status Management

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(Guid procedureId, string newStatus)
        {
            try
            {
                // If completing procedure, redirect to completion form
                if (newStatus == "Completed")
                {
                    return RedirectToAction(nameof(CompleteProcedure), new { id = procedureId });
                }

                var procedure = await _procedureService.GetProcedureByIdAsync(procedureId);
                if (procedure == null)
                {
                    TempData["ErrorMessage"] = "Procedure not found";
                    return RedirectToAction(nameof(Procedures));
                }

                var editModel = new ProcedureEditViewModel
                {
                    ProcedureId = procedure.ProcedureId,
                    PatientId = procedure.PatientId,
                    ProcedureDate = procedure.ProcedureDate,
                    ProcedureROI = procedure.ProcedureROI,
                    ProcedureDuration = procedure.ProcedureDuration,
                    ProcedureEquipmentUsed = procedure.ProcedureEquipmentUsed,
                    ProcedureRemarks = procedure.ProcedureRemarks,
                    ProcedureStatus = newStatus, // Update status
                    ProcedureNextDate = procedure.ProcedureNextDate,
                    PreviousProcedureId = procedure.PreviousProcedureId,
                    IsActive = procedure.IsActive
                };

                var result = await _procedureService.UpdateProcedureAsync(editModel);

                if (result)
                {
                    TempData["SuccessMessage"] = $"Procedure status changed to {newStatus} successfully";
                }
                else
                {
                    TempData["ErrorMessage"] = "Error changing procedure status";
                }
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Error changing procedure status";
            }

            return RedirectToAction(nameof(Details), new { id = procedureId });
        }

        [HttpGet]
        public async Task<IActionResult> CompleteProcedure(Guid id)
        {
            var procedure = await _procedureService.GetProcedureByIdAsync(id);
            if (procedure == null)
            {
                return NotFound();
            }

            var model = new ProcedureCompletionViewModel
            {
                ProcedureId = id,
                PatientName = procedure.Patient?.PatientName,
                ProcedureROI = procedure.ProcedureROI,
                ProcedureDate = procedure.ProcedureDate,
                DischargeDate = DateTime.Now.Date,
                NextProcedureDate = procedure.ProcedureNextDate
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteProcedure(ProcedureCompletionViewModel model)
        {
            if (ModelState.IsValid)
            {
                var procedure = await _procedureService.GetProcedureByIdAsync(model.ProcedureId);
                if (procedure == null)
                {
                    return NotFound();
                }

                // Update procedure with completion details
                var editModel = new ProcedureEditViewModel
                {
                    ProcedureId = procedure.ProcedureId,
                    PatientId = procedure.PatientId,
                    ProcedureDate = procedure.ProcedureDate,
                    ProcedureROI = procedure.ProcedureROI,
                    ProcedureDuration = procedure.ProcedureDuration,
                    ProcedureEquipmentUsed = procedure.ProcedureEquipmentUsed,
                    ProcedureRemarks = $"{procedure.ProcedureRemarks}\n\n--- COMPLETION DETAILS ---\nIR Consultant Remarks: {model.IRConsultantRemarks}\nDischarge Date: {model.DischargeDate?.ToString("dd/MM/yyyy")}\nCompletion Notes: {model.CompletionNotes}",
                    ProcedureStatus = "Completed",
                    ProcedureNextDate = model.NextProcedureDate,
                    PreviousProcedureId = procedure.PreviousProcedureId,
                    IsActive = procedure.IsActive
                };

                var result = await _procedureService.UpdateProcedureAsync(editModel);

                if (result)
                {
                    TempData["SuccessMessage"] = "Procedure completed successfully";
                    return RedirectToAction(nameof(PrintSummary), new { id = model.ProcedureId });
                }
                else
                {
                    TempData["ErrorMessage"] = "Error completing procedure";
                }
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> PrintSummary(Guid id)
        {
            var procedure = await _procedureService.GetProcedureDetailsAsync(id);
            if (procedure == null)
            {
                return NotFound();
            }

            return View(procedure);
        }

        #endregion


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(Guid procedureId, string newStatus)
        {
            try
            {
                // Validate status
                var validStatuses = new[] { "Scheduled", "In-Progress", "Completed", "Cancelled" };
                if (!validStatuses.Contains(newStatus))
                {
                    return Json(new { success = false, message = "Invalid status provided" });
                }

                var result = await _procedureService.UpdateProcedureStatusAsync(procedureId, newStatus);

                if (result)
                {
                    return Json(new
                    {
                        success = true,
                        message = $"Procedure status updated to {newStatus} successfully"
                    });
                }
                else
                {
                    return Json(new { success = false, message = "Procedure not found or error updating status" });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating procedure status" });
            }
        }



    }
}
