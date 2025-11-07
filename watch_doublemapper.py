import os
import time
import subprocess
import logging
from datetime import datetime

def setup_logging():
    logging.basicConfig(
        filename='doublemapper_watch.log', 
        level=logging.INFO,
        format='%(asctime)s - %(message)s'
    )

def get_pid_of_process(process_name="SapphireCore"):
    """Get PID of target process using pgrep"""
    try:
        result = subprocess.run(['pgrep', '-f', process_name], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            pids = result.stdout.strip().split('\n')
            if pids and pids[0]:
                pid = int(pids[0])
                logging.info(f"Found {process_name} with PID {pid}")
                return pid
        logging.info(f"{process_name} not found")
        return None
    except Exception as e:
        logging.error(f"Error finding {process_name}: {e}")
        return None

def process_exists(pid):
    """Check if process exists using kill -0"""
    try:
        result = subprocess.run(['kill', '-0', str(pid)], 
                              capture_output=True)
        return result.returncode == 0
    except:
        return False

def get_oom_score(pid):
    """Get OOM score using cat"""
    try:
        result = subprocess.run(['cat', f'/proc/{pid}/oom_score'], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            oom_score = int(result.stdout.strip())
            logging.info(f"OOM score for PID {pid}: {oom_score}")
            return oom_score
        return None
    except Exception as e:
        logging.error(f"Error reading OOM score for PID {pid}: {e}")
        return None

def get_memory_info(pid):
    """Get memory info using cat /proc/pid/status"""
    try:
        result = subprocess.run(['grep', '-E', '^(VmSize|VmRSS|VmPeak)', f'/proc/{pid}/status'], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            memory_info = {}
            for line in result.stdout.strip().split('\n'):
                if line:
                    key, value = line.split(':', 1)
                    memory_info[key.strip()] = value.strip()
            return memory_info
        return None
    except Exception as e:
        logging.error(f"Error reading memory info for PID {pid}: {e}")
        return None

def get_doublemapper_count(pid):
    """Count doublemapper entries using grep"""
    try:
        result = subprocess.run(['grep', '-c', 'doublemapper', f'/proc/{pid}/maps'], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            count = int(result.stdout.strip())
            logging.info(f"Doublemapper entries for PID {pid}: {count}")
            return count
        return 0
    except Exception as e:
        logging.error(f"Error counting doublemapper entries for PID {pid}: {e}")
        return 0

def get_deleted_doublemapper_count(pid):
    """Count deleted doublemapper entries"""
    try:
        result = subprocess.run(['grep', '-c', 'doublemapper (deleted)', f'/proc/{pid}/maps'], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            count = int(result.stdout.strip())
            return count
        return 0
    except Exception as e:
        logging.error(f"Error counting deleted doublemapper entries for PID {pid}: {e}")
        return 0

def get_thread_count(pid):
    """Get thread count using ls /proc/pid/task"""
    try:
        result = subprocess.run(['ls', f'/proc/{pid}/task'], 
                              capture_output=True, text=True)
        if result.returncode == 0:
            threads = len(result.stdout.strip().split('\n'))
            return threads
        return 0
    except Exception as e:
        logging.error(f"Error counting threads for PID {pid}: {e}")
        return 0

def monitor_process():
    """Main monitoring loop"""
    setup_logging()
    process_name = "Doublemapper"
    
    logging.info("Starting doublemapper monitor")
    
    while True:
        pid = get_pid_of_process(process_name)
        
        if pid is None:
            logging.info(f"{process_name} not running, waiting...")
            time.sleep(10)
            continue
            
        if not process_exists(pid):
            logging.info(f"Process {pid} no longer exists")
            time.sleep(10)
            continue
        
        # Collect metrics
        oom_score = get_oom_score(pid)
        memory_info = get_memory_info(pid)
        doublemapper_total = get_doublemapper_count(pid)
        doublemapper_deleted = get_deleted_doublemapper_count(pid)
        thread_count = get_thread_count(pid)
        
        # Log summary
        vm_size = memory_info.get('VmSize', 'N/A') if memory_info else 'N/A'
        vm_rss = memory_info.get('VmRSS', 'N/A') if memory_info else 'N/A'
        
        logging.info(f"PID: {pid}, Threads: {thread_count}, "
                    f"VmSize: {vm_size}, VmRSS: {vm_rss}, "
                    f"OOM Score: {oom_score}, "
                    f"Doublemapper Total: {doublemapper_total}, "
                    f"Doublemapper Deleted: {doublemapper_deleted}")
        
        # Alert on high counts
        if doublemapper_total > 1000:
            logging.warning(f"HIGH DOUBLEMAPPER COUNT: {doublemapper_total}")
        
        if doublemapper_deleted > 100:
            logging.warning(f"HIGH DELETED DOUBLEMAPPER COUNT: {doublemapper_deleted}")
        
        time.sleep(20)

if __name__ == "__main__":
    monitor_process()