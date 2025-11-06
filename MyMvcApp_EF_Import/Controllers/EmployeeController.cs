using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using CsvHelper;
using System.Globalization;
using System.IO;
using ExcelDataReader;

namespace MyMvcApp.Controllers
{
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const int PageSize = 5;

        public EmployeeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string search, int page = 1)
        {
            var query = _context.Employees.AsQueryable();

            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(e => e.Name.Contains(search) || e.Designation.Contains(search));
            }

            var totalCount = await query.CountAsync();
            var employees = await query
                .OrderBy(e => e.Name)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            ViewBag.Search = search;

            return View(employees);
        }

        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Employee emp)
        {
            if (!ModelState.IsValid) return View(emp);

            _context.Add(emp);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var emp = await _context.Employees.FindAsync(id);
            if (emp == null) return NotFound();
            return View(emp);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Employee emp)
        {
            if (!ModelState.IsValid) return View(emp);

            _context.Update(emp);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int id)
        {
            var emp = await _context.Employees.FindAsync(id);
            if (emp != null)
            {
                _context.Employees.Remove(emp);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // ---------------- BULK UPLOAD ----------------

        [HttpPost]
        public async Task<IActionResult> ImportCsv(Microsoft.AspNetCore.Http.IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please select a CSV file to upload.";
                return RedirectToAction("Index");
            }

            var employees = new List<Employee>();
            try
            {
                using (var stream = new StreamReader(file.OpenReadStream()))
                using (var csv = new CsvReader(stream, CultureInfo.InvariantCulture))
                {
                    // Expect header: Name,Address,Designation
                    var records = csv.GetRecordsAsync<Employee>();
                    await foreach (var r in records)
                    {
                        employees.Add(r);
                    }
                }

                if (employees.Count > 0)
                {
                    _context.Employees.AddRange(employees);
                    await _context.SaveChangesAsync();
                }

                TempData["Message"] = $"{employees.Count} employees imported successfully from CSV!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "CSV import failed: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ImportExcel(Microsoft.AspNetCore.Http.IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please select an Excel file to upload.";
                return RedirectToAction("Index");
            }

            var employees = new List<Employee>();
            try
            {
                System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

                using (var stream = file.OpenReadStream())
                using (var reader = ExcelReaderFactory.CreateReader(stream))
                {
                    var first = true;
                    while (reader.Read())
                    {
                        // Skip header row
                        if (first)
                        {
                            first = false;
                            continue;
                        }

                        var name = reader.GetValue(0)?.ToString();
                        var address = reader.GetValue(1)?.ToString();
                        var designation = reader.GetValue(2)?.ToString();

                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            employees.Add(new Employee
                            {
                                Name = name,
                                Address = address,
                                Designation = designation
                            });
                        }
                    }
                }

                if (employees.Count > 0)
                {
                    _context.Employees.AddRange(employees);
                    await _context.SaveChangesAsync();
                }

                TempData["Message"] = $"{employees.Count} employees imported successfully from Excel!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Excel import failed: " + ex.Message;
            }

            return RedirectToAction("Index");
        }
    }
}
