# SLAvatarBridge

A bridge between Second Life avatars and AI systems using LibreMetaverse and .NET.

## Features

- Login to Second Life
- Send and receive local chat
- Console-based interface
- Movement actions
- Avatar interaction
- 2D Lidar perception sensor
- Real-time AI integration via UDP
- Autonomous navigation & reinforcement learning

## Technology

- C# / .NET 10
- LibreMetaverse 3.5.1
- Python 3.x & PyTorch

## Quick Start

1. Start the Python AI brain server:
   ```bash
   python dqn_brain.py
   ```
   *(Note: Use `Ctrl + Break` / `Ctrl + Pause` on Windows or `Ctrl + C` on Linux to stop the server.)*

2. Build and run the C# bridge:
   ```bash
   dotnet run
   ```

## Project Status

Early development.
