# NetMap Project Instructions

This is a C# WPF application for network device discovery and upstream analysis using MVVM architecture.

## Project Structure
- **Models/**: Network device and interface data models
- **ViewModels/**: MVVM ViewModels with command binding
- **Views/**: WPF windows and user controls
- **Services/**: Network discovery and analysis services

## Key Features
- Network subnet scanning for device discovery
- Traceroute functionality for path analysis
- Real-time ping testing and response monitoring
- Network interface enumeration and analysis
- MVVM architecture with data binding

## Technologies
- .NET 8.0 WPF application
- Microsoft.Toolkit.Mvvm for MVVM implementation
- System.Net.NetworkInformation for network operations
- System.Management for system queries

## Development Guidelines
- Follow MVVM pattern strictly
- Use async/await for network operations
- Implement proper error handling
- Use ObservableCollections for data binding
- Follow WPF data binding best practices
- Treat all compiler warnings as failures - code must compile warning-free