# Orders Management API

A RESTful Orders Management API developed using **.NET 8** as part of a Senior Software Developer Assessment.

## Project Overview

This application provides order management functionality, including creating orders, retrieving order details, validating product stock, and handling duplicate requests using idempotency.

## Technology Stack

- C#
- .NET 8
- ASP.NET Core Web API
- Entity Framework Core
- SQLite
- Swagger / OpenAPI
- xUnit
- Integration Testing

## Project Structure

```text
OrdersManagement/
│
├── Orders.Api/
│   ├── Controllers/
│   ├── Data/
│   ├── DTOs/
│   ├── Models/
│   ├── Services/
│   ├── Program.cs
│   └── appsettings.json
│
├── Orders.Tests/
│   ├── Infrastructure/
│   ├── IntegrationTests/
│   └── UnitTest1.cs
│
├── OrdersManagement.slnx
└── README.md
```

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | `/orders` | Create a new order |
| GET | `/orders` | Retrieve orders with pagination |
| GET | `/orders/{id}` | Retrieve an order by ID |

## Create Order

**Endpoint:** `POST /orders`

**Required Header:**

```http
Idempotency-Key: unique-request-key
```

**Request Body:**

```json
{
  "customerName": "John Smith",
  "items": [
    {
      "productId": 2,
      "quantity": 2
    }
  ]
}
```

**Successful Response:** `201 Created`

```json
{
  "id": 2,
  "customerName": "John Smith",
  "total": 1000,
  "items": [
    {
      "productId": 2,
      "quantity": 2,
      "unitPrice": 500
    }
  ]
}
```

## Key Features

- RESTful API design.
- Order creation and retrieval.
- Product stock validation.
- Order total calculation.
- Idempotency handling to prevent duplicate order creation.
- SQLite database integration using Entity Framework Core.
- Swagger API documentation.
- Automated testing.

## Run the Application

**Prerequisites:** .NET 8 SDK.

Clone the repository:

```bash
git clone https://github.com/jeyaseelandev-ship-it/OrdersManagement.git
```

Navigate to the project directory:

```bash
cd OrdersManagement
```

Run the API:

```bash
dotnet run --project Orders.Api
```

Open Swagger in your browser using the URL shown in the terminal, followed by `/swagger`.

## Run Automated Tests

```bash
dotnet test Orders.Tests/Orders.Tests.csproj
```

## GitHub Repository

https://github.com/jeyaseelandev-ship-it/OrdersManagement

---

**Developed as part of a Senior Software Developer Assessment.**