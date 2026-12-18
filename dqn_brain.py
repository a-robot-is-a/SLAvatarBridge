import os
import socket
import struct
import random
from collections import deque
import torch
import torch.nn as nn
import torch.optim as optim

MODEL_PATH = "dqn_avatar.pth"

# --- 1. Kompaktes Q-Network (19 Inputs -> 64 -> 64 -> 4 Actions) ---
class DQN(nn.Module):
    def __init__(self, input_dim=19, output_dim=4):
        super().__init__()
        self.net = nn.Sequential(
            nn.Linear(input_dim, 64),
            nn.ReLU(),
            nn.Linear(64, 64),
            nn.ReLU(),
            nn.Linear(64, output_dim)
        )

    def forward(self, x):
        return self.net(x)

device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
print(f"[PYTORCH] Nutze Device: {device}")

policy_net = DQN().to(device)

# Vorhandenes Modell laden, falls schon trainiert wurde
if os.path.exists(MODEL_PATH):
    policy_net.load_state_dict(torch.load(MODEL_PATH, map_location=device))
    print(f"[PYTORCH] Gespeichertes Modell '{MODEL_PATH}' geladen.")

optimizer = optim.Adam(policy_net.parameters(), lr=1e-3)
loss_fn = nn.MSELoss()
memory = deque(maxlen=10000)

# Hyperparameter
BATCH_SIZE = 32
GAMMA = 0.95
epsilon = 0.9 if not os.path.exists(MODEL_PATH) else 0.2
EPSILON_MIN = 0.05
EPSILON_DECAY = 0.9995

last_state = None
last_action = None
episode_count = 0

# --- 2. UDP Server starten ---
sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
sock.bind(("127.0.0.1", 5005))
print("[UDP] Brain-Server bereit auf 127.0.0.1:5005...")

def train_step():
    if len(memory) < BATCH_SIZE:
        return
    batch = random.sample(memory, BATCH_SIZE)
    states, actions, rewards, next_states, dones = zip(*batch)

    states_t = torch.tensor(states, dtype=torch.float32, device=device)
    actions_t = torch.tensor(actions, dtype=torch.long, device=device).unsqueeze(1)
    rewards_t = torch.tensor(rewards, dtype=torch.float32, device=device)
    next_states_t = torch.tensor(next_states, dtype=torch.float32, device=device)
    dones_t = torch.tensor(dones, dtype=torch.float32, device=device)

    q_values = policy_net(states_t).gather(1, actions_t).squeeze(1)

    with torch.no_grad():
        max_next_q = policy_net(next_states_t).max(1)[0]
        target_q = rewards_t + GAMMA * max_next_q * (1.0 - dones_t)

    loss = loss_fn(q_values, target_q)
    optimizer.zero_grad()
    loss.backward()
    optimizer.step()

try:
    while True:
        data, addr = sock.recvfrom(1024)
        if len(data) != 84:
            continue

        unpacked = struct.unpack('<21f', data)
        state = unpacked[:19]
        reward = unpacked[19]
        done = unpacked[20]

        if last_state is not None:
            memory.append((last_state, last_action, reward, state, done))
            train_step()

        if random.random() < epsilon:
            action = random.randint(0, 3)
        else:
            with torch.no_grad():
                state_t = torch.tensor(state, dtype=torch.float32, device=device).unsqueeze(0)
                action = int(policy_net(state_t).argmax(dim=1).item())

        epsilon = max(EPSILON_MIN, epsilon * EPSILON_DECAY)

        if done > 0.5:
            last_state = None
            last_action = None
            episode_count += 1
            torch.save(policy_net.state_dict(), MODEL_PATH)
            print(f"[TRAIN] Episode {episode_count} beendet! Modell gespeichert | Epsilon: {epsilon:.3f}")
        else:
            last_state = state
            last_action = action

        sock.sendto(struct.pack('<i', action), addr)

except KeyboardInterrupt:
    torch.save(policy_net.state_dict(), MODEL_PATH)
    print(f"\n[PYTORCH] Beendet. Modell in '{MODEL_PATH}' gesichert.")
